// 圖片/影片管理：左邊選資料夾，右邊是裡面的檔案
function initImagePage(page) {
  'use strict';

  const folderField = document.getElementById('folderId');
  const tree = document.getElementById('folders');
  const byId = id => document.getElementById(id);
  let folders = [];

  const table = tHerd.queryTable('#fileTable', page.url.list, { tab: '#tab', keyword: '#keyword', folderId: '#folderId' }, {
    order: [],
    columns: [
      { data: null, orderable: false, render: tHerd.cell.check('name') },
      { data: null, orderable: false, render: (row, type) => type === 'display' ? thumbButton(row) : '' },
      { data: 'name', className: 'cell-wrap', render: (name, type, row) => type === 'display' ? nameCell(row) : name },
      { data: 'usages', orderable: false, className: 'cell-tags', render: tHerd.cell.tags('沒有使用') },
      { data: 'isActive', orderable: false, className: 'text-center', render: tHerd.cell.toggle('name') },
      { data: null, orderable: false, render: tHerd.cell.buttons(['edit', 'remove']) }
    ]
  });
  const picked = tHerd.rowSelect('#fileTable');

  function thumbButton(row) {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'image-cell';
    button.dataset.action = 'edit';
    button.setAttribute('aria-label', `「${row.name}」的圖片資訊`);
    button.append(tHerd.images.thumb(row));
    return button;
  }

  function nameCell(row) {
    const facts = [row.folder, row.size, tHerd.cell.dateTime(row.createdDate, 'display')].filter(Boolean)
      .map(fact => `<span class="d-inline-block me-2">${tHerd.escapeHtml(fact)}</span>`).join(' ');
    return `<div class="fw-semibold text-break">${tHerd.escapeHtml(row.name)}</div>`
      + (row.caption ? `<div class="small text-break">${tHerd.escapeHtml(row.caption)}</div>` : '')
      + `<div class="small text-muted">${facts}</div>`;
  }

  // ---------- 資料夾 ----------
  const currentFolder = () => folders.find(folder => String(folder.folderId) === folderField.value);

  function folderButton(folder) {
    const button = document.createElement('button');
    const on = String(folder.folderId) === folderField.value;
    button.type = 'button';
    button.className = 'folder-item' + (on ? ' active' : '');
    button.style.setProperty('--depth', folder.depth);
    if (on) button.setAttribute('aria-current', 'true');

    const icon = document.createElement('i');
    icon.className = `fa-${on ? 'solid fa-folder-open' : 'regular fa-folder'}`;
    const name = document.createElement('span');
    name.className = 'folder-name';
    name.textContent = name.title = folder.folderName;
    button.append(icon, name);
    if (folder.isLocked) {
      const lock = document.createElement('i');
      lock.className = 'fa-solid fa-lock folder-lock';
      lock.title = '其他頁面選圖固定使用，不能改名、搬移或刪除';
      lock.setAttribute('aria-label', '固定使用');
      button.append(lock);
    }
    const count = document.createElement('span');
    count.className = 'folder-count';
    count.textContent = folder.files.toLocaleString();
    button.append(count);
    button.addEventListener('click', () => openFolder(folder.folderId));
    return button;
  }

  function showFolders() {
    const folder = currentFolder();
    if (!folder) folderField.value = '';
    tree.replaceChildren(
      folderButton({ folderId: '', folderName: '全部檔案', depth: 0, files: folders.filter(f => f.depth === 0).reduce((sum, f) => sum + f.files, 0) }),
      ...folders.map(folderButton));
    byId('folderTitle').textContent = folder ? folder.path.split('/').join(' / ') : '全部檔案';
    byId('folderActions').classList.toggle('d-none', !folder || folder.isLocked);
  }

  function openFolder(id) {
    folderField.value = id;
    showFolders();
    table.ajax.reload();
  }

  async function loadFolders() {
    try {
      const response = await fetch(page.url.folders);
      if (!response.ok) throw new Error('HTTP ' + response.status);
      folders = await response.json();
      showFolders();
    } catch (error) {
      console.error(error);
      tree.textContent = '資料夾讀取失敗，請重新整理頁面';
    }
  }

  const saved = result => {
    tHerd.done(result.message);
    loadFolders();
    table.ajax.reload(null, false);
  };

  const editFolder = (title, query) => tHerd.dialog({ title, url: `${page.url.folderForm}?${new URLSearchParams(query)}`, onSaved: saved });
  byId('btnCreateFolder').addEventListener('click', () => editFolder('新增資料夾', { parentId: folderField.value }));
  byId('btnEditFolder').addEventListener('click', () => editFolder('改名或搬移資料夾', { id: folderField.value }));
  byId('btnRemoveFolder').addEventListener('click', async e => {
    const folder = currentFolder();
    const button = e.currentTarget;
    const ok = await tHerd.confirm({ title: `刪除資料夾「${folder.folderName}」？`, text: '裡面沒有檔案和資料夾才能刪除', confirmText: '刪除', danger: true });
    const result = ok && await tHerd.post(page.url.removeFolder, { id: folder.folderId }, { button, errorTitle: '沒有刪除' });
    if (!result) return;
    tHerd.done(result.message);
    folderField.value = folder.parentId ?? '';
    await loadFolders();
    table.ajax.reload();
  });

  // ---------- 檔案 ----------
  const idsOf = rows => rows.map(row => row.fileId);

  async function remove(rows, button) {
    const names = rows.map(row => `「${row.name}」`).join('');
    const ok = await tHerd.confirm({
      title: rows.length === 1 ? `刪除${names}？` : `刪除勾選的 ${rows.length} 個檔案？`,
      text: (rows.length === 1 ? '' : names + '\n') + '刪除後圖庫就看不到，不能復原。正在使用的檔案不會被刪除',
      confirmText: '刪除',
      danger: true
    });
    const result = ok && await tHerd.post(page.url.remove, { ids: idsOf(rows) }, { button, errorTitle: '沒有刪除' });
    if (result) saved(result);
  }

  async function setActive(rows, isActive, button) {
    const warning = !isActive && tHerd.images.disableWarning(rows.filter(row => row.isActive));
    if (warning && !await tHerd.confirm({ title: `停用勾選的 ${rows.length} 個檔案？`, text: warning, confirmText: '停用', danger: true })) return;
    const result = await tHerd.post(page.url.setActive, { ids: idsOf(rows), isActive }, { button });
    if (result) saved(result);
  }

  function move(rows) {
    tHerd.dialog({
      title: `移動 ${rows.length} 個檔案`,
      template: '#moveTemplate',
      onReady: modal => {
        const form = modal.querySelector('form');
        form.elements.folderId.append(...folders.map(folder => new Option(folder.path, folder.folderId)));
        tHerd.selectValue(form.elements.folderId, folderField.value);
        idsOf(rows).forEach(id => {
          const input = document.createElement('input');
          input.type = 'hidden';
          input.name = 'ids';
          input.value = id;
          form.append(input);
        });
      },
      onSaved: saved
    });
  }

  const withPicked = (id, action, run) => byId(id).addEventListener('click', e => {
    const rows = picked();
    if (rows.length) run(rows, e.currentTarget); else tHerd.warn(`請先勾選要${action}的檔案`);
  });
  withPicked('btnEnable', '啟用', (rows, button) => setActive(rows, true, button));
  withPicked('btnDisable', '停用', (rows, button) => setActive(rows, false, button));
  withPicked('btnMove', '移動', move);
  withPicked('btnBulkRemove', '刪除', remove);

  tHerd.rowActions('#fileTable', {
    edit: async row => { if (await tHerd.images.edit(row.fileId)) table.ajax.reload(null, false); },
    remove: (row, button) => remove([row], button),
    toggle: (row, input) => tHerd.toggleActive(input, {
      url: page.url.setActive,
      data: { ids: [row.fileId] },
      confirm: on => !on && tHerd.images.disableWarning([row]),
      done: () => table.ajax.reload(null, false)
    })
  });

  byId('btnUpload').addEventListener('click', async () => {
    const folder = currentFolder();
    if (!folder || !folder.progId) {
      tHerd.warn('請先在左邊點第二層的資料夾（例如 PROD 底下的 Products），檔案會放進那裡');
      return;
    }
    const ids = await tHerd.images.upload({ moduleId: folder.moduleId, progId: folder.progId });
    if (!ids.length) return;
    loadFolders();
    table.ajax.reload();
  });

  loadFolders();
}
