// 一般的維護清單：查詢、新增與修改的表單、啟用開關、單筆與勾選刪除。
//   tHerd.crudList('#表格', { noun 資料叫什麼, key 主鍵欄位, label 名稱欄位, url: { list, form, setActive, remove },
//     fields, order, columns, size 表單寬度, onForm(對話框), confirmActive(開或關, 那一列) })
// 表格加 class="grid-select"；columns 不含第一欄的勾選與最後一欄的操作。
// 頁面上要有 #btnCreate（新增）與 #btnBulkRemove（刪除勾選）
(function () {
  'use strict';

  tHerd.crudList = function (tableSelector, page) {
    const table = tHerd.queryTable(tableSelector, page.url.list, page.fields, {
      order: page.order,
      columns: [
        { data: null, orderable: false, render: tHerd.cell.check(page.label) },
        ...page.columns,
        { data: null, orderable: false, render: tHerd.cell.buttons(['edit', 'remove']) }
      ]
    });
    const picked = tHerd.rowSelect(tableSelector);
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

    tHerd.rowActions(tableSelector, {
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
  };
})();
