// FAQ、分類、關鍵字三頁共用：清單、新增與修改的表單、啟用開關、單筆與勾選刪除。
//   initFaqPage({ noun 資料叫什麼, key 主鍵欄位, label 名稱欄位, url, fields, order, columns, size, onForm, confirmActive })
// columns 不含第一欄的勾選與最後一欄的操作
function initFaqPage(page) {
    'use strict';

    const table = tHerd.queryTable('#faqTable', page.url.list, page.fields, {
        order: page.order,
        columns: [
            { data: null, orderable: false, render: tHerd.cell.check(page.label) },
            ...page.columns,
            { data: null, orderable: false, render: tHerd.cell.buttons(['edit', 'remove']) }
        ]
    });
    const picked = tHerd.rowSelect('#faqTable');
    const reload = () => table.ajax.reload(null, false);

    const openForm = row => tHerd.dialog({
        title: (row ? '編輯' : '新增') + page.noun,
        size: page.size,
        url: page.url.form + (row ? '?id=' + encodeURIComponent(row[page.key]) : ''),
        onReady: page.onForm,
        onSaved: result => {
            tHerd.done(result.message);
            reload();
        }
    });

    async function remove(rows, button) {
        const names = rows.map(row => `「${row[page.label]}」`).join('');
        const ok = await tHerd.confirm({
            title: rows.length === 1 ? `刪除${page.noun}${names}？` : `刪除勾選的 ${rows.length} 筆${page.noun}？`,
            text: (rows.length === 1 ? '' : names + '\n') + '刪除後不能復原',
            confirmText: '刪除',
            danger: true
        });
        const result = ok && await tHerd.post(page.url.remove, { ids: rows.map(row => row[page.key]) }, { button: button, errorTitle: '沒有刪除' });
        if (!result) return;
        tHerd.done(result.message);
        reload();
    }

    tHerd.rowActions('#faqTable', {
        edit: openForm,
        remove: (row, button) => remove([row], button),
        toggle: (row, input) => tHerd.toggleActive(input, { url: page.url.setActive, data: { id: row[page.key] }, confirm: page.confirmActive && (on => page.confirmActive(on, row)), done: reload })
    });
    document.getElementById('btnCreate').addEventListener('click', () => openForm());
    document.getElementById('btnBulkRemove').addEventListener('click', e => {
        const rows = picked();
        if (rows.length) remove(rows, e.currentTarget); else tHerd.warn(`請先勾選要刪除的${page.noun}`);
    });
    return table;
}

// 清單上的一排小標籤
function tagCell(empty) {
    return (items, type) => {
        if (type !== 'display') return items.join(' ');
        return items.length ? items.map(item => `<span class="badge badge-tag">${tHerd.escapeHtml(item)}</span>`).join(' ') : `<span class="text-muted">${empty}</span>`;
    };
}
