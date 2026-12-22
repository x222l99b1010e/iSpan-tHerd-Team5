// 庫存清單與異動紀錄共用

// 帶查詢區的清單：按「查詢」或在關鍵字按 Enter 重新查，條件跟著記在網址
function stockTable(selector, url, fields, options) {
    const table = $(selector).DataTable(Object.assign({
        serverSide: true,
        processing: true,
        searching: false,
        ajax: {
            url: url,
            data: d => { Object.keys(fields).forEach(name => { d[name] = document.querySelector(fields[name]).value; }); }
        }
    }, options, tHerd.listState(selector, fields)));

    $('#btnSearch').on('click', () => table.ajax.reload());
    $('#keyword').on('keydown', e => { if (e.key === 'Enter') table.ajax.reload(); });
    return table;
}

// 匯出目前查到的全部資料，條件和順序與畫面相同
function bindStockExport(table, url) {
    $('#exportMenu').on('click', '[data-format]', function () {
        tHerd.download(url + '?' + $.param(Object.assign({ format: this.dataset.format }, table.ajax.params())), { button: this });
    });
}

// 「庫存操作」視窗：品牌 → 商品 → SKU 一層一層選，選好 SKU 顯示目前庫存
function bindStockMove(modal, productsUrl, skusUrl) {
    const brand = modal.querySelector('#moveBrand');
    const product = modal.querySelector('#moveProduct');
    const sku = modal.querySelector('[name="SkuId"]');
    const stock = modal.querySelector('#moveStock');
    const qty = modal.querySelector('[name="Qty"]');
    const made = modal.querySelector('[name="ManufactureDate"]');
    const expire = modal.querySelector('[name="ExpireDate"]');
    const purchase = modal.querySelector('#actionPurchase');
    let skus = [];
    let expireEdited = false;

    const selectedSku = () => skus.find(s => String(s.skuId) === sku.value);
    const action = () => (modal.querySelector('[name="Action"]:checked') || {}).value;

    // 讀下一層的選項；讀取期間又改了上一層時，丟掉舊的結果
    async function load(select, parent, url, valueField, emptyText) {
        select.replaceChildren();
        select.disabled = true;
        if (!parent.value) return [];
        const asked = parent.value;
        const response = await fetch(url + asked);
        if (parent.value !== asked) return null;
        if (!response.ok) {
            tHerd.error('選單讀取失敗，請重新選擇');
            return [];
        }
        const items = await response.json();
        select.append(new Option(items.length ? '請選擇' : emptyText, ''));
        items.forEach(item => select.append(new Option(item.label, item[valueField])));
        select.disabled = !items.length;
        return items;
    }

    async function loadSkus() {
        const items = await load(sku, product, skusUrl + '?productId=', 'skuId', '沒有啟用中的 SKU');
        if (!items) return;
        skus = items;
        if (items.length === 1) sku.selectedIndex = 1;
        showStock();
    }

    function showStock() {
        const s = selectedSku();
        const adding = action() !== 'Decrease';
        stock.textContent = !s ? '' : [
            `目前庫存 ${s.stockQty}`,
            s.room === null ? '沒有設定最大庫存量' : `還能增加 ${s.room}`,
            `可以減少 ${s.removable}` + (s.batchQty < s.stockQty ? `（有 ${s.stockQty - s.batchQty} 件沒有批號，不能從這裡減少）` : ''),
            `再訂購點 ${s.reorderPoint}`,
            `安全庫存量 ${s.safetyStockQty}`
        ].join('，');
        const max = s && action() ? (adding ? s.room : s.removable) : null;
        if (max === null) qty.removeAttribute('max'); else qty.max = max;
        fillExpire();
    }

    // 製造日期加保存天數；使用者自己改過到期日就不再蓋掉
    function fillExpire() {
        const s = selectedSku();
        if (expireEdited || !s || !s.shelfLifeDays || !made.value) return;
        const date = new Date(made.value + 'T00:00:00Z');
        date.setUTCDate(date.getUTCDate() + s.shelfLifeDays);
        expire.value = date.toISOString().slice(0, 10);
    }

    brand.addEventListener('change', async () => {
        const blocked = brand.value !== '' && brand.selectedOptions[0].dataset.purchasable !== 'true';
        purchase.disabled = blocked;
        if (blocked) purchase.checked = false;
        const items = await load(product, brand, productsUrl + '?brandId=', 'productId', '這個品牌沒有商品');
        if (items) loadSkus();
    });
    product.addEventListener('change', loadSkus);
    sku.addEventListener('change', showStock);
    made.addEventListener('change', fillExpire);
    expire.addEventListener('change', () => { expireEdited = expire.value !== ''; });
    modal.addEventListener('change', e => {
        if (e.target.name !== 'Action') return;
        // 減少庫存用不到日期
        modal.querySelectorAll('[data-adding]').forEach(field => {
            field.classList.toggle('d-none', e.target.value === 'Decrease');
            field.querySelector('input').disabled = e.target.value === 'Decrease';
        });
        showStock();
    });
}

// 入庫的到期日已經過了就再問一次，多半是日期打錯
function confirmExpired(form) {
    const expire = form.elements.ExpireDate;
    const today = new Date().toLocaleDateString('sv-SE', { timeZone: 'Asia/Taipei' });
    if (expire.disabled || !expire.value || expire.value >= today) return true;
    return tHerd.confirm({ text: `到期日 ${expire.value} 已經過了，確定要入庫嗎？過期的批號不會出貨`, confirmText: '仍要入庫', danger: true });
}
