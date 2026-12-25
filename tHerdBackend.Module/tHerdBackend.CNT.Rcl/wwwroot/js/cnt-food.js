// 食材編輯頁：基本資料與營養數值各自存檔。數值存好、加入或刪除後只重讀數值那一塊，上面沒存的基本資料不受影響
function initFoodPage(page) {
  'use strict';

  const form = document.getElementById('foodForm');
  const area = document.getElementById('values');
  const BAD_NUMBER = '有欄位填錯了：含量與標準差只能填 0 以上的數字，樣本數要是整數';

  form.addEventListener('submit', async e => {
    e.preventDefault();
    if (!window.jQuery(form).valid()) return;
    const result = await tHerd.post(form.action, new FormData(form), { button: e.submitter, form });
    if (!result) return;
    form.elements.Version.value = result.version;
    form.dispatchEvent(new Event('form:saved'));
    tHerd.done(result.message);
  });

  const inputs = row => Array.from(row.querySelectorAll('input'));
  const changedRows = () => Array.from(area.querySelectorAll('[data-value]'))
    .filter(row => inputs(row).some(input => input.value !== input.defaultValue || input.validity.badInput));

  function refresh() {
    const count = changedRows().length;
    document.getElementById('btnSaveValues').disabled = count === 0;
    document.getElementById('changedHint').textContent = count === 0 ? '' : `${count} 筆還沒儲存`;
  }

  async function load() {
    try {
      const response = await fetch(`${page.url.values}/${page.id}`);
      if (!response.ok) throw new Error('HTTP ' + response.status);
      area.innerHTML = await response.text();
    } catch (error) {
      console.error(error);
      area.innerHTML = '<p class="text-danger">營養數值讀取失敗，請重新整理頁面</p>';
      return;
    }
    tHerd.help(area);
    const analyte = document.getElementById('addAnalyte');
    if (analyte) tHerd.searchSelect(analyte, { placeholder: '選擇營養素，可以打字搜尋' });
  }

  // 加入、刪除之後會重讀，還沒存的修改要先處理
  function hasUnsaved() {
    if (changedRows().length === 0) return false;
    tHerd.warn('請先儲存營養數值的修改');
    return true;
  }

  function findBad(scope) {
    const bad = inputs(scope).find(input => !input.checkValidity());
    if (!bad) return false;
    tHerd.warn(BAD_NUMBER).then(() => bad.focus());
    return true;
  }

  // 含量高得不尋常時後端先不存，回傳提醒；確認沒有填錯才再送一次，取消就留在畫面上讓人修改
  async function send(url, data, button) {
    const post = () => tHerd.post(`${url}/${page.id}`, data, { button });
    let result = await post();
    if (result && result.warning) {
      const ok = await tHerd.confirm({ title: '含量特別高，要照樣儲存嗎？', text: result.warning, confirmText: '照樣儲存' });
      if (!ok) return;
      data.append('confirmed', 'true');
      result = await post();
    }
    if (!result) return;
    tHerd.done(result.message);
    await load();
  }

  area.addEventListener('input', e => { if (e.target.closest('[data-value]')) refresh(); });

  area.addEventListener('submit', e => {
    e.preventDefault();
    if (hasUnsaved() || findBad(e.target)) return;
    if (!e.target.elements.AnalyteId.value) {
      tHerd.warn('請選擇營養素');
      return;
    }
    send(page.url.add, new FormData(e.target), e.submitter);
  });

  area.addEventListener('click', async e => {
    const button = e.target.closest('button');
    if (!button) return;
    if (button.id === 'btnSaveValues') {
      const rows = changedRows();
      if (rows.some(findBad)) return;
      const data = new FormData();
      rows.forEach((row, i) => {
        data.append(`values[${i}].MeasurementId`, row.dataset.value);
        data.append(`values[${i}].Version`, row.dataset.version);
        inputs(row).forEach(input => data.append(`values[${i}].${input.name}`, input.value));
      });
      send(page.url.save, data, button);
    } else if (button.hasAttribute('data-remove') && !hasUnsaved()) {
      const row = button.closest('[data-value]');
      const ok = await tHerd.confirm({ title: `刪除「${row.dataset.name}」這筆數值？`, text: '刪除後不能復原', confirmText: '刪除', danger: true });
      if (ok) send(page.url.remove, { measurementId: row.dataset.value }, button);
    }
  });

  window.addEventListener('beforeunload', e => { if (changedRows().length > 0) e.preventDefault(); });
  load();
}
