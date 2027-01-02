// 共用文字編輯器（TinyMCE）：
//   tHerd.richEditor(textarea, { height, basic, images, samples })
//     basic    只有粗體、清單、連結、表格：前台或信件不保留顏色與對齊的內容用
//     images   { moduleId, progId }：工具列多一顆「圖片」，從圖庫選或上傳後插入
//     samples  [{ title, html }]：工具列多一顆「範例版型」
// 內容改動時同步回 textarea，表單照一般欄位取值；放在對話框裡時，關閉對話框會一併清掉
(function () {
    'use strict';

    var SAMPLE_CSS = 'body { font-size: 1rem; line-height: 1.6; } img { max-width: 100%; height: auto; }'
        + '.two-column-container { display: flex; flex-wrap: wrap; gap: 1.5rem; }'
        + '.two-column-container .column { flex: 1 1 40%; min-width: 0; }';

    // 基本模式的內容會經過後端的白名單，style 與 border 留不住，底線和表格框線改用留得住的寫法
    var BASIC_CSS = '.table-bordered { border-collapse: collapse; } .table-bordered td, .table-bordered th { border: 1px solid #ced4da; padding: .25rem .5rem; }';
    var BASIC_OPTIONS = {
        formats: { underline: { inline: 'u', exact: true } },
        table_default_attributes: { class: 'table table-bordered' },
        table_default_styles: {},
        table_appearance_options: false,
        table_advtab: false,
        table_cell_advtab: false,
        table_row_advtab: false
    };

    // 編輯器自己的小視窗（插入連結、表格）開在對話框外面，不讓對話框把焦點搶回去
    document.addEventListener('focusin', function (e) {
        if (e.target.closest && e.target.closest('.tox-tinymce-aux')) e.stopImmediatePropagation();
    }, true);

    tHerd.richEditor = function (textarea, options) {
        var o = options || {};
        if (!window.tinymce) {
            tHerd.warn('文字編輯器載入失敗，請檢查網路後重新整理');
            return Promise.resolve(null);
        }

        return tinymce.init(Object.assign(o.basic ? Object.assign({}, BASIC_OPTIONS) : {}, {
            target: textarea,
            height: o.height || 420,
            // 用開放原始碼授權（GPL）的版本，沒有設定時編輯器會停用
            license_key: 'gpl',
            // 語言檔由 _RichEditor 載入，代碼要和檔案裡的一樣
            language: 'zh-TW',
            branding: false,
            promotion: false,
            elementpath: false,
            plugins: 'link lists table code',
            menubar: false,
            toolbar: (o.basic ? ['undo redo', 'blocks', 'bold italic underline', 'bullist numlist', 'link table', 'code']
                : ['undo redo', 'blocks', 'bold italic underline forecolor', 'alignleft aligncenter alignright', 'bullist numlist',
                    'link table' + (o.images ? ' pickimage' : ''), (o.samples ? 'samples ' : '') + 'code']).join(' | '),
            block_formats: '段落=p; 大標題=h2; 中標題=h3; 小標題=h4',
            content_style: o.basic ? SAMPLE_CSS + BASIC_CSS : SAMPLE_CSS,
            // 網址一律保留完整，預設會改成相對路徑，換到前台就對不到檔案
            relative_urls: false,
            remove_script_host: false,
            paste_data_images: false,
            setup: function (editor) {
                editor.on('input change undo redo', function () {
                    editor.save();
                    textarea.dispatchEvent(new Event('input', { bubbles: true }));
                });
                // 貼上或拖進來的圖片沒有存進圖庫，存檔時會消失，所以直接擋下並說明
                ['paste', 'drop'].forEach(function (type) {
                  editor.on(type, function (e) {
                    var data = e.clipboardData || e.dataTransfer;
                    if (!data || !Array.prototype.some.call(data.files, function (file) { return file.type.indexOf('image/') === 0; })) return;
                    if (data.getData('text/html')) return;
                    e.preventDefault();
                    tHerd.warn(o.images ? '圖片不能直接貼上，請按工具列的「圖片」從圖庫選擇或上傳' : '這裡只能輸入文字，不能放圖片');
                  });
                });
                if (o.images) addImageButton(editor, o.images);
                if (o.samples) addSampleButton(editor, o.samples);

                var modal = textarea.closest('.modal');
                if (modal) modal.addEventListener('hidden.bs.modal', function () { editor.remove(); });
            }
        })).then(function (editors) { return editors[0] || null; });
    };

    function addImageButton(editor, target) {
        editor.ui.registry.addButton('pickimage', {
            icon: 'image',
            tooltip: '插入圖片',
            onAction: function () {
                tHerd.images.pick(target).then(function (files) {
                    editor.focus();
                    files.forEach(function (file) {
                        editor.insertContent(editor.dom.createHTML('img', { src: file.fileUrl, alt: file.altText || '' }));
                    });
                });
            }
        });
    }

    function addSampleButton(editor, samples) {
        editor.ui.registry.addMenuButton('samples', {
            text: '範例版型',
            fetch: function (callback) {
                callback(samples.map(function (sample) {
                    return { type: 'menuitem', text: sample.title, onAction: function () { editor.insertContent(sample.html); } };
                }));
            }
        });
    }
})();
