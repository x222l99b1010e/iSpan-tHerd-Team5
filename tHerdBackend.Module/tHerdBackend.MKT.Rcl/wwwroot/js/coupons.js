// 優惠券：清單與月曆由 mkt-page.js 處理，這裡是優惠券自己的欄位、表單與使用門檻
function initCoupons(url) {
    'use strict';
    const count = value => Number(value).toLocaleString('zh-TW');

    initMktPage({
        name: '優惠券',
        viewKey: 'mktCouponView',
        url: url,
        columns: [
            {
                data: 'name', className: 'cell-wrap',
                render: (name, type, row) => type !== 'display' ? name
                    : `${tHerd.escapeHtml(name)}<div class="small text-muted">${tHerd.escapeHtml(row.code)}｜${tHerd.escapeHtml(row.campaign)}</div>`
                        + (row.ranks.length ? `<div class="small text-muted">限 ${tHerd.escapeHtml(row.ranks.join('、'))}</div>` : '')
            },
            {
                data: null, orderable: false,
                render: (data, type, row) => (row.amount > 0 ? '折 ' + tHerd.money(row.amount) : `折 ${row.percent}%`)
                    + `<div class="small text-muted">滿 ${tHerd.escapeHtml(row.threshold)}</div>`
            },
            mktColumns.period,
            {
                data: 'leftQty', className: 'text-end',
                render: (left, type, row) => type !== 'display' ? left
                    : `${count(left)}／${count(row.totQty)}${left === 0 ? '<div class="small text-muted">已領完</div>' : ''}`
            },
            mktColumns.state
        ],
        onForm: modal => {
            const form = modal.querySelector('form');

            // 選了活動就把活動期間顯示在旁邊，填時間時對照用
            const campaign = form.elements.CampaignId;
            const showPeriod = () => { modal.querySelector('#campaignPeriod').textContent = campaign.selectedOptions[0].dataset.period || ''; };
            campaign.addEventListener('change', showPeriod);
            showPeriod();

            const showUnit = () => {
                modal.querySelector('#discountUnit').textContent = form.elements.DiscountType.value === 'percent' ? '%' : '元';
            };
            form.querySelectorAll('[name="DiscountType"]').forEach(radio => radio.addEventListener('change', showUnit));
            showUnit();
        }
    });

    // ---------- 使用門檻 ----------
    function openRules() {
        return tHerd.dialog({ title: '使用門檻', size: 'lg', url: url.rules, onReady: modal => bindRules(modal) });
    }

    function bindRules(modal) {
        const edit = (title, id) => tHerd.dialog({
            title: title,
            url: url.ruleForm + (id ? '?id=' + id : ''),
            onSaved: result => {
                tHerd.toast(result.message);
                // 清單是伺服器產生的，重新讀一次換掉內容；優惠券清單上的門檻也跟著更新
                fetch(url.rules).then(response => response.text()).then(html => {
                    modal.querySelector('.modal-body').replaceWith(document.createRange().createContextualFragment(html).querySelector('.modal-body'));
                    tHerd.help(modal);
                });
                $('#mktTable').DataTable().ajax.reload(null, false);
            }
        });
        modal.addEventListener('click', e => {
            const button = e.target.closest('[data-rule]');
            if (button) edit(button.dataset.rule ? '修改使用門檻' : '新增使用門檻', button.dataset.rule);
        });
    }

    document.getElementById('btnRules').addEventListener('click', openRules);
}
