// 訂單清單：直接在清單上改狀態、勾選後批次修改或列印出貨單
function initOrders(url) {
    'use strict';

    const options = JSON.parse(document.getElementById('statusOptions').textContent);
    const NAMES = { payment: '付款狀態', shipping: '配送狀態', order: '訂單狀態' };
    // 改了就不能再改回來的狀態，先說明後果再問一次
    const CONFIRM = {
        'payment:refunded': '改成已退款後不能再改付款狀態。系統不會自動退款給顧客，請先確認款項已經退了',
        'shipping:returned': '改成退回後不能再改配送狀態。商品不會自動加回庫存，檢查後請到庫存管理入庫',
        'order:cancelled': '取消後不能再改回來。還沒出貨的商品會加回庫存，用掉的優惠券會退還會員；已經付的款項要另外退'
    };
    const textOf = (field, value) => (options[field].find(o => o.value === value) || { text: value }).text;

    // 只列出可以改成的狀態，現在的值一定在裡面
    function statusCell(field) {
        return (cell, type, row) => {
            if (type !== 'display') return cell.text;
            const items = options[field].filter(o => o.value === cell.value || cell.allowed.includes(o.value))
                .map(o => `<option value="${tHerd.escapeHtml(o.value)}"${o.value === cell.value ? ' selected' : ''}>${tHerd.escapeHtml(o.text)}</option>`);
            if (!options[field].some(o => o.value === cell.value)) {
                items.unshift(`<option value="${tHerd.escapeHtml(cell.value)}" selected>${tHerd.escapeHtml(cell.text)}（不在選項裡）</option>`);
            }
            return `<select class="form-select form-select-sm" data-status="${field}" aria-label="${NAMES[field]} ${tHerd.escapeHtml(row.orderNo)}"`
                + `${items.length === 1 ? ' disabled' : ''}>${items.join('')}</select>`;
        };
    }

    const table = tHerd.queryTable('#orderTable', url.list, {
        keyword: '#keyword', payment: '#payment', shipping: '#shipping', order: '#order', from: '#from', to: '#to'
    }, {
        order: [[7, 'desc']],
        columns: [
            {
                data: 'orderId', orderable: false,
                render: (id, type, row) => `<input type="checkbox" class="form-check-input" data-check value="${id}" aria-label="勾選 ${tHerd.escapeHtml(row.orderNo)}">`
            },
            {
                data: 'orderNo',
                render: (no, type) => type === 'display' ? `<button type="button" class="btn btn-link p-0" data-action="details">${tHerd.escapeHtml(no)}</button>` : no
            },
            { data: 'memberName', orderable: false, render: tHerd.cell.text },
            { data: 'payment', orderable: false, render: statusCell('payment') },
            { data: 'shipping', orderable: false, render: statusCell('shipping') },
            { data: 'order', orderable: false, render: statusCell('order') },
            { data: 'total', className: 'text-end', render: tHerd.cell.money },
            { data: 'createdDate', render: tHerd.cell.dateTime },
            { data: 'isVisibleToMember', orderable: false, className: 'text-center', render: tHerd.cell.toggle('orderNo', 'visible', '前台顯示') }
        ]
    });
    const element = table.table().node();
    const reload = () => table.ajax.reload(null, false);

    tHerd.rowActions('#orderTable', {
        details: row => tHerd.dialog({ title: '訂單 ' + row.orderNo, size: 'lg', url: url.details + '?id=' + row.orderId }),
        visible: (row, input) => tHerd.toggleActive(input, { url: url.visible, data: { id: row.orderId } })
    });

    // ---------- 改狀態 ----------
    element.addEventListener('change', async e => {
        const select = e.target.closest('[data-status]');
        if (!select) return;
        const row = table.row(select.closest('tr')).data();
        const field = select.dataset.status;
        const from = row[field].value;
        const to = select.value;
        const warning = CONFIRM[`${field}:${to}`];
        const ok = !warning || await tHerd.confirm({
            title: `訂單 ${row.orderNo} 改成「${textOf(field, to)}」？`, text: warning, confirmText: '確定修改', danger: true
        });
        const result = ok && await tHerd.post(url.change, { orderId: row.orderId, field: field, from: from, to: to }, { button: select });
        if (!result) {
            select.value = from;
            return;
        }
        // 多行代表有單號、庫存這類要看清楚的內容
        if (result.message.includes('\n')) tHerd.success(result.message); else tHerd.toast(result.message);
        reload();
    });

    // ---------- 勾選 ----------
    const checkAll = document.getElementById('checkAll');
    const boxes = () => [...element.querySelectorAll('[data-check]')];
    const checked = () => boxes().filter(box => box.checked).map(box => box.value);

    function showChecked() {
        const count = checked().length;
        boxes().forEach(box => box.closest('tr').classList.toggle('is-selected', box.checked));
        checkAll.checked = count > 0 && count === boxes().length;
        checkAll.indeterminate = count > 0 && !checkAll.checked;
    }
    checkAll.addEventListener('change', () => {
        boxes().forEach(box => { box.checked = checkAll.checked; });
        showChecked();
    });
    element.addEventListener('change', e => { if (e.target.matches('[data-check]')) showChecked(); });
    table.on('draw', showChecked);

    function requireChecked() {
        const ids = checked();
        if (!ids.length) tHerd.warn('請先勾選訂單');
        return ids;
    }

    document.getElementById('btnPrint').addEventListener('click', () => {
        const ids = requireChecked();
        if (ids.length) window.open(url.print + '?' + ids.map(id => 'ids=' + id).join('&'), '_blank', 'noopener');
    });

    document.getElementById('btnBulk').addEventListener('click', () => {
        const ids = requireChecked();
        if (!ids.length) return;
        tHerd.dialog({
            title: '批次修改狀態',
            url: url.bulk,
            onReady: modal => bindBulk(modal, ids),
            onSubmit: form => {
                const field = form.elements.Field.value.toLowerCase();
                const warning = CONFIRM[`${field}:${form.elements.To.value}`];
                return !warning || tHerd.confirm({ title: `${ids.length} 張訂單改成「${textOf(field, form.elements.To.value)}」？`, text: warning, confirmText: '確定修改', danger: true });
            },
            onSaved: result => {
                tHerd.success(result.message);
                reload();
            }
        });
    });

    function bindBulk(modal, ids) {
        const form = modal.querySelector('form');
        const select = form.elements.To;
        const all = [...select.options];
        modal.querySelector('#bulkCount').textContent = ids.length;
        ids.forEach(id => {
            const input = document.createElement('input');
            input.type = 'hidden';
            input.name = 'OrderIds';
            input.value = id;
            form.append(input);
        });
        const showOptions = () => {
            select.replaceChildren(...all.filter(o => !o.dataset.field || o.dataset.field === form.elements.Field.value));
            select.selectedIndex = 0;
        };
        form.addEventListener('change', e => { if (e.target.name === 'Field') showOptions(); });
        showOptions();
    }

    // ---------- 快速選擇區間 ----------
    const quick = document.getElementById('quickRange');
    const from = document.getElementById('from');
    const to = document.getElementById('to');
    quick.addEventListener('change', () => {
        const day = new Date(new Date().toLocaleDateString('sv-SE', { timeZone: 'Asia/Taipei' }) + 'T00:00:00Z');
        if (quick.value) {
            to.value = day.toISOString().slice(0, 10);
            const date = day.getUTCDate();
            day.setUTCMonth(day.getUTCMonth() - Number(quick.value));
            // 3/31 往前一個月沒有 2/31，會跑到 3 月，改取 2 月最後一天
            if (day.getUTCDate() !== date) day.setUTCDate(0);
            from.value = day.toISOString().slice(0, 10);
        } else {
            from.value = '';
            to.value = '';
        }
        table.ajax.reload();
    });
    [from, to].forEach(input => input.addEventListener('change', () => { quick.value = ''; }));
}
