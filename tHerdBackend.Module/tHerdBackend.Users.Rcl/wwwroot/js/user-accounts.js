// 員工管理、會員管理共用：清單、新增與詳細視窗、清單上直接改姓名／Email／電話、啟用開關
(function () {
    'use strict';

    var TABLE = '#accountTable';

    // userAccounts.init({ url: { form, active, field }, noun, deactivate(姓名), createTable(columns), onReady, onSubmit })
    //   createTable 收到的 columns(欄) 產生整份欄位，那一欄放在電話和啟用之間
    // 回傳 { table, saved(後端回應) }
    function init(options) {
        var table = options.createTable(function (extra) {
            return [
                { data: 'userNumberId' },
                { data: 'lastName', render: editable('LastName') },
                { data: 'firstName', render: editable('FirstName') },
                { data: 'email', render: editable('Email') },
                { data: 'phoneNumber', render: editable('PhoneNumber') },
                extra,
                {
                    data: 'isActive', className: 'text-center',
                    render: function (on, type, row) {
                        return row.isDeleted ? '<span class="badge bg-secondary">已刪除</span>' : tHerd.cell.toggle('name').apply(this, arguments);
                    }
                },
                { data: 'createdDate', render: tHerd.cell.dateTime },
                { data: null, orderable: false, render: tHerd.cell.buttons([{ action: 'details', text: '詳細', icon: 'pen-to-square', kind: 'primary' }]) }
            ];
        });
        var reload = function () { table.ajax.reload(null, false); };

        // 有隨機密碼要轉交時，要讓人複製，不能只閃一下提示
        function saved(result) {
            reload();
            if (result.password) tHerd.showSecret(result.message, result.password);
            else tHerd.toast(result.message);
        }
        function openForm(id) {
            tHerd.dialog({
                title: id ? options.noun + '詳細資料' : '新增' + options.noun,
                url: options.url.form + (id ? '?id=' + encodeURIComponent(id) : ''),
                size: id ? 'lg' : undefined,
                onReady: options.onReady,
                onSubmit: options.onSubmit,
                onSaved: saved
            });
        }

        document.getElementById('btnCreate').addEventListener('click', function () { openForm(); });
        tHerd.rowActions(TABLE, {
            details: function (row) { openForm(row.id); },
            toggle: function (row, input) {
                tHerd.toggleActive(input, {
                    url: options.url.active,
                    data: { id: row.id },
                    confirm: function (on) { return on ? '' : options.deactivate(row.name); },
                    done: reload
                });
            }
        });
        bindInlineEdit(table, options.url.field);
        return { table: table, saved: saved };
    }

    // 清單裡可以直接改的欄位：點兩下，或用 Tab 移到上面按 Enter 開始改
    function editable(field) {
        return function (value, type, row) {
            if (type !== 'display') return value;
            if (row.isDeleted) return tHerd.escapeHtml(value);
            return '<span class="cell-edit" role="button" tabindex="0" title="點兩下修改" data-field="' + field + '">'
                + tHerd.escapeHtml(value) + '</span>';
        };
    }

    // Enter 或離開欄位時儲存，Esc 還原；內容沒變就不送出（改 Email 會登出對方，不能因為點到就送）
    function bindInlineEdit(table, url) {
        var element = document.querySelector(TABLE);

        function start(cell) {
            if (cell.isContentEditable) return;
            cell.dataset.original = cell.textContent;
            cell.contentEditable = 'true';
            cell.focus();
            var range = document.createRange();
            range.selectNodeContents(cell);
            var selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(range);
        }

        function finish(cell, save) {
            if (!cell.isContentEditable) return;
            cell.contentEditable = 'false';
            var original = cell.dataset.original.trim();
            var value = cell.textContent.trim();
            if (!save || value === original) {
                cell.textContent = original;
                return;
            }
            var row = table.row(cell.closest('tr')).data();
            tHerd.post(url, { id: row.id, field: cell.dataset.field, value: value }).then(function (result) {
                if (result) tHerd.toast(result.message);
                table.ajax.reload(null, false);
            });
        }

        element.addEventListener('dblclick', function (e) {
            var cell = e.target.closest('.cell-edit');
            if (cell) start(cell);
        });
        element.addEventListener('keydown', function (e) {
            var cell = e.target.closest('.cell-edit');
            if (!cell) return;
            if (e.key === 'Enter') {
                // 中文輸入法選字的 Enter 不算
                if (!tHerd.isEnter(e)) return;
                e.preventDefault();
                if (cell.isContentEditable) finish(cell, true);
                else start(cell);
            } else if (e.key === 'Escape' && cell.isContentEditable) {
                e.stopPropagation();
                finish(cell, false);
            }
        });
        element.addEventListener('focusout', function (e) {
            var cell = e.target.closest('.cell-edit');
            if (cell) finish(cell, true);
        });
        // 貼上只取文字，不帶格式
        element.addEventListener('paste', function (e) {
            if (!e.target.closest('.cell-edit')) return;
            e.preventDefault();
            document.execCommand('insertText', false, e.clipboardData.getData('text/plain').replace(/\s+/g, ' '));
        });
    }

    window.userAccounts = { init: init };
})();
