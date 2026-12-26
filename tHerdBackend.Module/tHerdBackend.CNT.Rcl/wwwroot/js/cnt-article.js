// 文章編輯頁：基本資料、內容區塊、排程各自存檔，互不影響
function initArticlePage(page) {
  'use strict';

  const form = document.getElementById('articleForm');
  const blocks = document.getElementById('blocks');
  const schedules = document.getElementById('schedules');
  const query = (url, params) => url + '?' + new URLSearchParams(params);

  // ---------- 基本資料 ----------
  tHerd.searchSelect(form.querySelector('[name="TagIds"]'), { placeholder: '選擇標籤，可以打字搜尋' });

  const isPaid = () => form.elements.IsPaid.value === 'true';

  // 免費文章用不到價格與試閱字數
  function showPaidFields() {
    form.querySelectorAll('[data-paid]').forEach(field => {
      field.classList.toggle('d-none', !isPaid());
      field.querySelector('input').disabled = !isPaid();
    });
  }
  form.querySelectorAll('[name="IsPaid"]').forEach(radio => radio.addEventListener('change', showPaidFields));
  showPaidFields();

  const confirmFree = () => isPaid() || !page.isPaid || page.buyers === 0 || tHerd.confirm({
    title: '改成免費？',
    text: `已經有 ${page.buyers} 人付費購買，改成免費不會自動退款`,
    confirmText: '改成免費',
    danger: true
  });

  const DRAFT = '0';
  const confirmDraft = () => form.elements.Status.value !== DRAFT || page.isDraft || page.buyers === 0 || tHerd.confirm({
    title: '改成草稿？',
    text: `有 ${page.buyers} 位會員買過這篇文章，改成草稿後他們也看不到。\n只是不想再公開，請選「已下架」，他們可以繼續看。`,
    confirmText: '改成草稿',
    danger: true
  });

  form.addEventListener('submit', async e => {
    e.preventDefault();
    const button = e.submitter;
    if (!window.jQuery(form).valid() || !await confirmFree() || !await confirmDraft()) return;
    const result = await tHerd.post(form.action, new FormData(form), { button, form });
    if (!result) return;
    form.dispatchEvent(new Event('form:saved'));
    location.reload();
  });

  document.getElementById('btnPreview').addEventListener('click', () => tHerd.dialog({
    title: form.elements.Title.value || '預覽',
    size: 'lg',
    url: query(page.url.preview, { id: page.pageId })
  }));

  // ---------- 從後端重新讀一塊畫面 ----------
  async function load(target, url) {
    try {
      const response = await fetch(query(url, { pageId: page.pageId }));
      if (!response.ok) throw new Error('HTTP ' + response.status);
      target.innerHTML = await response.text();
    } catch (error) {
      console.error(error);
      target.innerHTML = '<p class="text-danger mb-0">讀取失敗，請重新整理頁面</p>';
    }
  }

  // ---------- 內容區塊 ----------
  const loadBlocks = async () => {
    await load(blocks, page.url.blocks.list);
    const list = blocks.querySelector('.block-list');
    if (!list) return;
    refreshMoves();
    if (window.Sortable) Sortable.create(list, { animation: 150, handle: '.block-handle', onEnd: e => { if (e.oldIndex !== e.newIndex) saveOrder(); } });
  };

  const items = () => Array.from(blocks.querySelectorAll('[data-block]'));

  function refreshMoves() {
    const all = items();
    all.forEach((item, i) => {
      item.querySelector('[data-move="-1"]').disabled = i === 0;
      item.querySelector('[data-move="1"]').disabled = i === all.length - 1;
    });
  }

  // 沒有存成功就重新讀一次，畫面才會和實際的順序一樣
  async function saveOrder() {
    refreshMoves();
    const result = await tHerd.post(page.url.blocks.reorder, { pageId: page.pageId, ids: items().map(item => item.dataset.block) });
    if (result) tHerd.toast(result.message);
    else loadBlocks();
  }

  const BLOCK_NAMES = { richtext: '文字', image: '圖片', cta: '按鈕連結' };
  const openBlock = (title, params, size) => tHerd.dialog({
    title,
    size,
    url: query(page.url.blocks.form, params),
    onReady: modal => {
      const html = modal.querySelector('[name="Html"]');
      if (html) tHerd.richEditor(html, { height: 480, images: { moduleId: 'CNT', progId: 'PageBlocks' } });
    },
    onSaved: result => {
      tHerd.done(result.message);
      loadBlocks();
    }
  });
  const sizeOf = type => type === 'richtext' ? 'xl' : undefined;

  document.querySelectorAll('[data-add]').forEach(button => button.addEventListener('click', () =>
    openBlock('新增' + BLOCK_NAMES[button.dataset.add], { id: 0, pageId: page.pageId, type: button.dataset.add }, sizeOf(button.dataset.add))));

  blocks.addEventListener('click', async e => {
    const button = e.target.closest('button');
    const item = button && button.closest('[data-block]');
    if (!item) return;
    const id = item.dataset.block;
    if (button.hasAttribute('data-edit')) {
      openBlock('編輯' + BLOCK_NAMES[item.dataset.type], { id }, sizeOf(item.dataset.type));
    } else if (button.dataset.move) {
      const other = button.dataset.move === '1' ? item.nextElementSibling : item.previousElementSibling;
      if (!other) return;
      if (button.dataset.move === '1') other.after(item); else other.before(item);
      button.focus();
      saveOrder();
    } else if (button.hasAttribute('data-remove')) {
      const ok = await tHerd.confirm({ title: '刪除這個區塊？', text: '刪除後不能復原', confirmText: '刪除', danger: true });
      const result = ok && await tHerd.post(page.url.blocks.remove, { id }, { button });
      if (!result) return;
      tHerd.done(result.message);
      loadBlocks();
    }
  });

  // ---------- 排程 ----------
  const loadSchedules = () => load(schedules, page.url.schedules.list);
  const openSchedule = (title, params) => tHerd.dialog({
    title,
    url: query(page.url.schedules.form, params),
    onSaved: result => {
      tHerd.done(result.message);
      loadSchedules();
    }
  });

  document.getElementById('btnAddSchedule').addEventListener('click', () => openSchedule('新增排程', { pageId: page.pageId }));
  schedules.addEventListener('click', async e => {
    const button = e.target.closest('button');
    if (!button) return;
    const id = button.closest('[data-schedule]').dataset.schedule;
    if (button.hasAttribute('data-edit')) {
      openSchedule('修改排程', { id });
      return;
    }
    const ok = await tHerd.confirm({ title: '刪除這筆排程？', confirmText: '刪除', danger: true });
    const result = ok && await tHerd.post(page.url.schedules.remove, { id }, { button });
    if (!result) return;
    tHerd.done(result.message);
    loadSchedules();
  });

  loadBlocks();
  loadSchedules();
}
