// 品牌版面編輯頁。區塊的內容都先留在這裡，按「儲存」才一次送出；後端整筆成功或整筆不存
(function () {
    'use strict';

    const NAMES = { Accordion: '重點說明', Article: '文章' };
    const SAMPLES = [
        {
            title: '左右雙欄',
            html: '<div class="two-column-container"><div class="column"><p>左欄內容</p></div><div class="column"><p>右欄內容</p></div></div><p>&nbsp;</p>'
        },
        {
            title: '提示框',
            html: '<div style="border: 1px solid #bde5f8; background-color: #f0faff; padding: 15px; border-radius: 5px;"><p>提示內容</p></div><p>&nbsp;</p>'
        },
        {
            title: '圖文文章',
            html: '<h2 style="text-align: center;">文章標題</h2><div class="two-column-container"><div class="column"><h3>小標題</h3><p>一段介紹文字。</p>'
                + '<ul><li>重點一</li><li>重點二</li><li>重點三</li></ul></div><div class="column"><p>在這一欄插入圖片</p></div></div>'
                + '<p style="text-align: center;">結尾或補充說明</p>'
        }
    ];

    const form = document.getElementById('layoutForm');
    const list = document.getElementById('blocks');
    const bannerBox = document.getElementById('banner');
    const bannerUrl = document.getElementById('bannerUrl');
    const all = JSON.parse(document.getElementById('layoutBlocks').textContent);
    const blocks = all.filter(block => block.type !== 'Banner');
    let banner = all.find(block => block.type === 'Banner') || null;

    const changed = () => form.dispatchEvent(new Event('change'));

    // ---------- 橫幅 ----------
    function renderBanner() {
        if (banner) {
            bannerBox.replaceChildren(tHerd.images.thumb(banner));
            if (banner.isHidden) {
                const note = document.createElement('div');
                note.className = 'form-text text-danger';
                note.textContent = '這張圖片已停用，前台不顯示橫幅。請到圖片管理啟用，或換一張。';
                bannerBox.append(note);
            }
        }
        else {
            const empty = document.createElement('div');
            empty.className = 'image-empty';
            empty.textContent = '沒有橫幅';
            bannerBox.replaceChildren(empty);
        }
        document.getElementById('removeBanner').classList.toggle('d-none', !banner);
        document.getElementById('bannerLink').classList.toggle('d-none', !banner);
    }
    bannerUrl.value = (banner && banner.linkUrl) || '';

    document.getElementById('pickBanner').addEventListener('click', async () => {
        const [file] = await tHerd.images.pick({ moduleId: 'SUP', progId: 'Banner', single: true });
        if (!file) return;
        banner = { type: 'Banner', fileId: file.fileId, fileUrl: file.fileUrl, altText: file.altText };
        renderBanner();
        changed();
    });
    document.getElementById('removeBanner').addEventListener('click', () => {
        banner = null;
        bannerUrl.value = '';
        renderBanner();
        changed();
    });

    // ---------- 內容區塊 ----------
    // 只取純文字：DOMParser 解析出來的文件不會執行 script，也不會載入圖片
    function excerpt(html) {
        const page = new DOMParser().parseFromString(html || '', 'text/html');
        const text = page.body.textContent.replace(/\s+/g, ' ').trim();
        const images = page.images.length ? `（含 ${page.images.length} 張圖片）` : '';
        return (text.length > 160 ? text.slice(0, 160) + '…' : text || '還沒有文字') + images;
    }

    function renderBlocks() {
        if (!blocks.length) {
            const empty = document.createElement('div');
            empty.className = 'image-empty';
            empty.textContent = '還沒有內容，用右上角的按鈕加入';
            list.replaceChildren(empty);
            return;
        }
        list.replaceChildren(...blocks.map((block, i) => {
            const card = document.getElementById('blockTemplate').content.firstElementChild.cloneNode(true);
            card.querySelector('[data-type]').textContent = NAMES[block.type];
            card.querySelector('[data-title]').textContent = block.title || '（沒有標題）';
            card.querySelector('[data-off]').classList.toggle('d-none', block.isActive);
            card.querySelector('[data-text]').textContent = excerpt(block.content);
            card.querySelector('[data-edit]').addEventListener('click', () => editBlock(block));
            card.querySelector('[data-remove]').addEventListener('click', () => removeBlock(block));
            card.querySelectorAll('[data-move]').forEach(button => {
                const to = i + Number(button.dataset.move);
                button.disabled = to < 0 || to >= blocks.length;
                button.addEventListener('click', () => {
                    blocks.splice(to, 0, blocks.splice(i, 1)[0]);
                    renderBlocks();
                    changed();
                });
            });
            return card;
        }));
    }

    function editBlock(block) {
        const isNew = !blocks.includes(block);
        tHerd.dialog({
            title: (isNew ? '新增' : '編輯') + NAMES[block.type],
            template: '#blockDialog',
            size: 'xl',
            onReady: modal => {
                const fields = modal.querySelector('form').elements;
                fields.title.value = block.title || '';
                fields.content.value = block.content || '';
                fields.isActive.checked = block.isActive;
                modal.addEventListener('shown.bs.modal', () => tHerd.richEditor(fields.content, {
                    images: { moduleId: 'SUP', progId: 'Article' },
                    samples: SAMPLES
                }), { once: true });
            },
            onApply: dialogForm => {
                if (window.tinymce) tinymce.triggerSave();
                block.title = dialogForm.elements.title.value.trim();
                block.content = dialogForm.elements.content.value;
                block.isActive = dialogForm.elements.isActive.checked;
                if (isNew) blocks.push(block);
                renderBlocks();
                changed();
            }
        });
    }

    async function removeBlock(block) {
        const ok = await tHerd.confirm({ text: `移除「${block.title || NAMES[block.type]}」？儲存版面後，這段內容會一起刪除`, confirmText: '移除', danger: true });
        if (!ok) return;
        blocks.splice(blocks.indexOf(block), 1);
        renderBlocks();
        changed();
    }

    document.querySelectorAll('[data-add]').forEach(button => {
        button.addEventListener('click', () => editBlock({ type: button.dataset.add, contentId: 0, title: '', content: '', isActive: true }));
    });

    // ---------- 儲存 ----------
    // 欄位名稱的編號就是送出的順序，錯誤訊息的位置跟著對上
    function addBlock(data, scope, i, block, names) {
        const prefix = `Blocks[${i}].`;
        data.append(prefix + 'Type', block.type);
        names.forEach(name => {
            const value = block[name[0].toLowerCase() + name.slice(1)];
            if (value !== null && value !== undefined) data.append(prefix + name, value);
        });
        scope.querySelectorAll('[data-block-error]').forEach(slot => { slot.setAttribute('data-valmsg-for', prefix + slot.dataset.blockError); });
    }

    form.addEventListener('submit', async e => {
        e.preventDefault();
        if (!$(form).valid()) return;

        const data = new FormData(form);
        data.append('activate', e.submitter ? e.submitter.value === 'true' : false);
        const offset = banner ? 1 : 0;
        if (banner) {
            banner.linkUrl = bannerUrl.value.trim();
            addBlock(data, bannerBox.closest('.card'), 0, banner, ['FileId', 'LinkUrl']);
        }
        blocks.forEach((block, i) => addBlock(data, list.children[i], i + offset, block, ['ContentId', 'Title', 'Content', 'IsActive']));

        const result = await tHerd.post(form.action, data, { button: e.submitter, form: form });
        if (!result) return;
        form.dispatchEvent(new CustomEvent('form:saved'));
        location.assign(form.dataset.listUrl);
    });

    renderBanner();
    renderBlocks();
})();
