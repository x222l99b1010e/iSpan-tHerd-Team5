// 共用圖片工具（視窗在 Views/Shared/_ImageTools，頁面的 Scripts 區段引用）。三個函式都回傳 Promise：
//   tHerd.images.pick({ moduleId, progId, excludeIds, single })  選圖片 → 選到的檔案陣列；取消為空陣列。single 只能選一張
//   tHerd.images.upload({ moduleId, progId })            上傳   → 新檔案編號陣列；取消為空陣列
//   tHerd.images.edit(fileId)                            圖片資訊 → 存檔後的 { altText }；取消為 null
// tHerd.images.disableWarning(files) 停用前要先問的話，每個檔案要有 usages（用在哪裡）
// tHerd.images.thumb(file) 產生縮圖，影片與其他檔案會換成對應的樣子
// 表單裡只要一張圖片時用 Views/Shared/_ImageField，按鈕由這支腳本接手
(function () {
    'use strict';

    var root = document.getElementById('imageTools');
    if (!root) return;
    tHerd.help(root);   // 視窗比共用腳本晚載入，問號要自己補

    function part(scope, name) { return root.querySelector('[data-' + scope + '="' + name + '"]'); }
    function modalOf(id) { return bootstrap.Modal.getOrCreateInstance(document.getElementById(id)); }

    function element(tag, className, text) {
        var node = document.createElement(tag);
        if (className) node.className = className;
        if (text) node.textContent = text;
        return node;
    }

    // 只接受 http(s)、站內路徑與本機預覽，其他（例如 javascript:）不放進網址
    function safeUrl(url) {
        var value = String(url || '').trim();
        return /^(https?:\/\/|blob:|\/(?!\/))/i.test(value) ? value : '';
    }

    function media(file) {
        var type = file.mimeType || '';
        var url = safeUrl(file.fileUrl);
        var node;
        if (url && type.indexOf('video/') === 0) {
            node = document.createElement('video');
            node.preload = 'metadata';
            node.muted = true;
            node.src = url;
        } else if (url && (type.indexOf('image/') === 0 || !type)) {
            node = document.createElement('img');
            node.loading = 'lazy';
            node.alt = file.altText || '';
            node.addEventListener('error', function () { node.replaceWith(element('i', 'fa-regular fa-image')); });
            node.src = url;
        } else {
            node = element('i', 'fa-regular fa-file');
        }
        return node;
    }

    function thumb(file) {
        var box = element('div', 'image-thumb');
        box.appendChild(media(file));
        return box;
    }

    function nameOf(file) {
        return file.altText || String(file.fileUrl || '').split('/').pop() || '（沒有名稱）';
    }

    // 開視窗並等它關閉；finish 收到「按了確定時留下的結果」
    function openModal(id, onShown) {
        var modalElement = document.getElementById(id);
        return new Promise(function (resolve) {
            if (onShown) modalElement.addEventListener('shown.bs.modal', onShown, { once: true });
            modalElement.addEventListener('hidden.bs.modal', resolve, { once: true });
            modalOf(id).show();
        });
    }

    // ---------- 選擇圖片 ----------
    var picker = {
        options: {},
        page: 1,
        pageCount: 1,
        chosen: new Map(),   // 換頁或重新查詢後仍保留已勾選的
        confirmed: false,
        request: 0
    };

    function updatePickerButtons() {
        part('picker', 'confirm').textContent = picker.options.single ? '使用這張' : picker.chosen.size ? '加入 ' + picker.chosen.size + ' 張' : '加入';
        part('picker', 'confirm').disabled = picker.chosen.size === 0;
        part('picker', 'prev').disabled = picker.page <= 1;
        part('picker', 'next').disabled = picker.page >= picker.pageCount;
    }

    function pickerTile(file) {
        var used = (picker.options.excludeIds || []).indexOf(file.fileId) !== -1;
        var tile = element('label', 'image-tile');
        tile.title = nameOf(file);
        var box = element('input', 'form-check-input');
        box.type = picker.options.single ? 'radio' : 'checkbox';
        box.name = 'pickedImage';
        box.disabled = used;
        box.checked = picker.chosen.has(file.fileId);
        box.setAttribute('aria-label', nameOf(file));
        box.addEventListener('change', function () {
            if (picker.options.single) picker.chosen.clear();
            if (box.checked) picker.chosen.set(file.fileId, file);
            else picker.chosen.delete(file.fileId);
            updatePickerButtons();
        });
        tile.append(box, thumb(file), element('span', 'image-name', used ? '已加入' : nameOf(file)));
        return tile;
    }

    function loadPicker(page) {
        var grid = part('picker', 'grid');
        var current = ++picker.request;   // 連續查詢時只採用最後一次的結果
        var query = new URLSearchParams({
            moduleId: picker.options.moduleId,
            progId: picker.options.progId,
            keyword: document.getElementById('imagePickerKeyword').value.trim(),
            page: page
        });
        grid.replaceChildren(element('div', 'image-empty', '載入中…'));

        return fetch(root.dataset.pickUrl + '?' + query)
            .then(function (response) {
                if (!response.ok) throw new Error('HTTP ' + response.status);
                return response.json();
            })
            .then(function (result) {
                if (current !== picker.request) return [];
                picker.page = result.page;
                picker.pageCount = Math.max(1, Math.ceil(result.total / result.pageSize));
                part('picker', 'page').textContent = '第 ' + picker.page + '／' + picker.pageCount + ' 頁，共 ' + result.total + ' 張';
                if (result.items.length) grid.replaceChildren.apply(grid, result.items.map(pickerTile));
                else grid.replaceChildren(element('div', 'image-empty', '找不到圖片，可以換個關鍵字或上傳新圖片'));
                grid.closest('.modal-body').scrollTop = 0;
                updatePickerButtons();
                return result.items;
            })
            .catch(function (error) {
                if (current !== picker.request) return [];
                console.error(error);
                grid.replaceChildren(element('div', 'image-empty', '圖片讀取失敗，請按「查詢」再試一次'));
                return [];
            });
    }

    function pick(options) {
        picker.options = options;
        picker.chosen.clear();
        picker.confirmed = false;
        document.getElementById('imagePickerKeyword').value = '';
        loadPicker(1);
        return showPicker();
    }

    function showPicker() {
        picker.uploading = false;
        return openModal('imagePicker').then(function () {
            if (picker.uploading) return uploadFromPicker();
            return picker.confirmed ? Array.from(picker.chosen.values()) : [];
        });
    }

    // 上傳完回到選擇視窗，剛上傳的直接勾好
    function uploadFromPicker() {
        return upload(Object.assign({ imagesOnly: true }, picker.options)).then(function (ids) {
            if (ids.length) {
                document.getElementById('imagePickerKeyword').value = '';
                loadPicker(1).then(function (items) {
                    var uploaded = items.filter(function (file) { return ids.indexOf(file.fileId) !== -1; });
                    if (picker.options.single) {
                        uploaded = uploaded.slice(0, 1);
                        picker.chosen.clear();
                    }
                    uploaded.forEach(function (file) { picker.chosen.set(file.fileId, file); });
                    part('picker', 'grid').replaceChildren.apply(part('picker', 'grid'), items.map(pickerTile));
                    updatePickerButtons();
                });
            }
            return showPicker();
        });
    }

    part('picker', 'search').addEventListener('click', function () { loadPicker(1); });
    part('picker', 'prev').addEventListener('click', function () { loadPicker(picker.page - 1); });
    part('picker', 'next').addEventListener('click', function () { loadPicker(picker.page + 1); });
    part('picker', 'clear').addEventListener('click', function () {
        document.getElementById('imagePickerKeyword').value = '';
        loadPicker(1);
    });
    document.getElementById('imagePickerKeyword').addEventListener('keydown', function (e) {
        if (e.key === 'Enter') { e.preventDefault(); loadPicker(1); }
    });
    part('picker', 'confirm').addEventListener('click', function () {
        picker.confirmed = true;
        modalOf('imagePicker').hide();
    });
    part('picker', 'upload').addEventListener('click', function () {
        picker.uploading = true;
        modalOf('imagePicker').hide();
    });

    // ---------- 上傳 ----------
    // options.imagesOnly：只收圖片（從選擇圖片視窗進來時）
    var rules = JSON.parse(root.dataset.rules);   // { 副檔名: { isImage, mb } }，和後端同一份
    var MEGABYTE = 1024 * 1024;
    var uploader = { options: {}, items: [], result: [] };   // items：{ file, url, row, alt, caption }，每個檔案的欄位跟著自己

    function updateUploader() {
        var button = part('uploader', 'confirm');
        button.textContent = uploader.items.length ? '上傳 ' + uploader.items.length + ' 個檔案' : '上傳';
        button.disabled = uploader.items.length === 0;
    }

    function extensionOf(file) { return (/\.([^.]+)$/.exec(file.name) || ['', ''])[1].toLowerCase(); }

    function problemOf(file) {
        var rule = rules[extensionOf(file)];
        if (!rule || (uploader.options.imagesOnly && !rule.isImage)) return '不是可以上傳的類型';
        if (file.size === 0) return '是空的檔案';
        if (file.size > rule.mb * MEGABYTE) return '超過 ' + rule.mb + ' MB';
        return null;
    }

    function addUploads(files) {
        var maxFiles = Number(root.dataset.maxFiles);
        var maxBatch = Number(root.dataset.maxBatchMb);
        var total = uploader.items.reduce(function (sum, item) { return sum + item.file.size; }, 0);
        var skipped = [];
        Array.from(files).forEach(function (file) {
            var problem = problemOf(file);
            if (!problem && uploader.items.length >= maxFiles) problem = '一次最多 ' + maxFiles + ' 個檔案';
            if (!problem && total + file.size > maxBatch * MEGABYTE) problem = '加起來超過 ' + maxBatch + ' MB，請分批上傳';
            if (problem) {
                skipped.push('「' + file.name + '」' + problem);
                return;
            }
            total += file.size;
            uploader.items.push(uploadItem(file));
        });
        if (skipped.length) tHerd.warn(skipped.join('\n'), '有檔案沒有加入');
        updateUploader();
    }

    function uploadItem(file) {
        var item = { file: file, url: URL.createObjectURL(file) };
        item.row = element('div', 'upload-item');

        var fields = element('div');
        item.alt = element('input', 'form-control');
        item.alt.placeholder = '替代文字（留空會用檔名）';
        item.alt.maxLength = root.dataset.maxAlt;
        item.alt.setAttribute('aria-label', file.name + ' 的替代文字');
        item.caption = element('input', 'form-control');
        item.caption.placeholder = '說明（選填）';
        item.caption.maxLength = root.dataset.maxCaption;
        item.caption.setAttribute('aria-label', file.name + ' 的說明');
        fields.append(element('div', 'upload-name', file.name + '（' + sizeText(file.size) + '）'), item.alt, item.caption);

        var remove = element('button', 'btn btn-sm btn-outline-danger', '移除');
        remove.type = 'button';
        remove.addEventListener('click', function () {
            uploader.items.splice(uploader.items.indexOf(item), 1);
            URL.revokeObjectURL(item.url);
            item.row.remove();
            updateUploader();
        });

        item.row.append(thumb({ fileUrl: item.url, mimeType: file.type || 'application/octet-stream', altText: '' }), fields, remove);
        part('uploader', 'list').appendChild(item.row);
        return item;
    }

    function clearUploads() {
        uploader.items.forEach(function (item) { URL.revokeObjectURL(item.url); });
        uploader.items = [];
        part('uploader', 'list').replaceChildren();
        updateUploader();
    }

    function upload(options) {
        uploader.options = options;
        uploader.result = [];
        part('uploader', 'input').accept = Object.keys(rules)
            .filter(function (extension) { return !options.imagesOnly || rules[extension].isImage; })
            .map(function (extension) { return '.' + extension; }).join(',');
        part('uploader', 'other').classList.toggle('d-none', !!options.imagesOnly);
        // 挑來放進內容的圖片前台要讀得到，只能放雲端，不用選存放位置
        part('uploader', 'target').classList.toggle('d-none', !!options.imagesOnly);
        if (options.imagesOnly) document.getElementById('uploadCloud').checked = true;
        clearUploads();
        return openModal('imageUploader').then(function () {
            clearUploads();
            return uploader.result;
        });
    }

    part('uploader', 'input').addEventListener('change', function (e) {
        addUploads(e.target.files);
        e.target.value = '';   // 移除後再選同一個檔案也要有反應
    });

    var drop = part('uploader', 'drop');
    ['dragenter', 'dragover', 'dragleave', 'drop'].forEach(function (type) {
        drop.addEventListener(type, function (e) {
            e.preventDefault();
            drop.classList.toggle('is-over', type === 'dragenter' || type === 'dragover');
            if (type === 'drop') addUploads(e.dataTransfer.files);
        });
    });

    part('uploader', 'confirm').addEventListener('click', function (e) {
        var data = new FormData();
        data.append('moduleId', uploader.options.moduleId);
        data.append('progId', uploader.options.progId);
        data.append('isExternal', root.querySelector('[name="uploadTarget"]:checked').value);
        uploader.items.forEach(function (item, i) {
            data.append('Meta[' + i + '].File', item.file);
            data.append('Meta[' + i + '].AltText', item.alt.value.trim());
            data.append('Meta[' + i + '].Caption', item.caption.value.trim());
        });
        e.target.textContent = '上傳中…';
        tHerd.post(root.dataset.uploadUrl, data, { button: e.target, errorTitle: '上傳失敗' }).then(function (result) {
            updateUploader();
            if (!result) return;
            uploader.result = result.fileIds || [];
            modalOf('imageUploader').hide();
            tHerd.done(result.message);
        });
    });

    function sizeText(bytes) {
        return bytes >= MEGABYTE ? (bytes / MEGABYTE).toFixed(1) + ' MB' : Math.max(1, Math.round(bytes / 1024)) + ' KB';
    }

    // ---------- 圖片資訊 ----------
    // 停用前要先問的話：列出用在哪裡，沒有地方在用時是空字串
    function disableWarning(files) {
        var used = files.filter(function (file) { return file.usages.length; });
        if (!used.length) return '';
        return used.map(function (file) { return (file.name ? '「' + file.name + '」' : '這個檔案') + '用在：' + file.usages.join('、'); }).join('\n')
            + '\n停用後，前台的商品、評價、廣告、文章、常見問題與品牌頁不再顯示，重新啟用就會恢復';
    }

    function edit(fileId) {
        var altText = '';
        var saved = null;
        return tHerd.dialog({
            title: '圖片資訊',
            size: 'lg',
            url: root.dataset.formUrl + '?id=' + encodeURIComponent(fileId),
            onSubmit: function (form) {
                altText = form.elements.AltText.value.trim();
                var active = form.querySelector('[type="checkbox"][name="IsActive"]');
                var warning = active.defaultChecked && !active.checked && disableWarning([{ usages: JSON.parse(form.dataset.usages) }]);
                return !warning || tHerd.confirm({ text: warning, confirmText: '停用', danger: true });
            },
            onSaved: function (result) {
                saved = { altText: altText };
                tHerd.done(result.message);
            }
        }).then(function (modal) {
            return modal && new Promise(function (resolve) {
                modal.addEventListener('hidden.bs.modal', function () { resolve(saved); });
            });
        });
    }

    // 單張圖片欄位（_ImageField）：對話框是後來才載入的，所以在 document 上接
    function setField(field, file) {
        var input = field.querySelector('input');
        input.value = file ? file.fileId : '';
        input.dispatchEvent(new Event('change', { bubbles: true }));
        field.querySelector('.image-field-preview').replaceChildren(file ? thumb(file) : element('div', 'image-empty', '還沒有選圖片'));
        var remove = field.querySelector('[data-image-remove]');
        if (remove) remove.classList.toggle('d-none', !file);
    }

    document.addEventListener('click', function (e) {
        var button = e.target.closest('[data-image-pick], [data-image-remove]');
        if (!button) return;
        var field = button.closest('.image-field');
        if (button.hasAttribute('data-image-remove')) {
            setField(field, null);
            return;
        }
        pick({ moduleId: field.dataset.moduleId, progId: field.dataset.progId, single: true }).then(function (files) {
            if (files.length) setField(field, files[0]);
        });
    });

    tHerd.images = { pick: pick, upload: upload, edit: edit, disableWarning: disableWarning, thumb: thumb, nameOf: nameOf };
})();
