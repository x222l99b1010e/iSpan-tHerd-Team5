// 員工管理、會員管理共用：清單上直接改姓名、Email、電話，以及啟用開關
(function () {
    'use strict';

    // 清單裡可以直接改的欄位：點兩下，或用 Tab 移到上面按 Enter 開始改
    function editableCell(field) {
        return function (value, type, row) {
            if (type !== 'display') return value;
            return '<span class="cell-edit" role="button" tabindex="0" title="點兩下修改"'
                + ' data-id="' + tHerd.escapeHtml(row.id) + '" data-field="' + field + '">'
                + tHerd.escapeHtml(value) + '</span>';
        };
    }

    function activeSwitch(value, type, row) {
        if (type !== 'display') return value;
        return '<div class="form-check form-switch table-switch"><input type="checkbox" role="switch"'
            + ' class="form-check-input is-active" data-id="' + tHerd.escapeHtml(row.id) + '"'
            + ' aria-label="啟用 ' + tHerd.escapeHtml(row.lastName + row.firstName) + '"' + (value ? ' checked' : '') + '></div>';
    }

    // Enter 或離開欄位時儲存，Esc 還原；內容沒變就不送出（改 Email 會登出對方，不能因為點到就送）
    function bindInlineEdit(tableElement, dataTable, url) {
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
            tHerd.post(url, { userId: cell.dataset.id, field: cell.dataset.field, value: value }).then(function (result) {
                if (result) cell.textContent = value;
                else dataTable.ajax.reload(null, false);
            });
        }

        tableElement.addEventListener('dblclick', function (e) {
            var cell = e.target.closest('.cell-edit');
            if (cell) start(cell);
        });
        tableElement.addEventListener('keydown', function (e) {
            var cell = e.target.closest('.cell-edit');
            if (!cell) return;
            if (e.key === 'Enter') {
                e.preventDefault();
                if (cell.isContentEditable) finish(cell, true);
                else start(cell);
            } else if (e.key === 'Escape' && cell.isContentEditable) {
                e.stopPropagation();
                finish(cell, false);
            }
        });
        tableElement.addEventListener('focusout', function (e) {
            var cell = e.target.closest('.cell-edit');
            if (cell) finish(cell, true);
        });
        // 貼上只取文字，不帶格式
        tableElement.addEventListener('paste', function (e) {
            if (!e.target.closest('.cell-edit')) return;
            e.preventDefault();
            document.execCommand('insertText', false, e.clipboardData.getData('text/plain').replace(/\s+/g, ' '));
        });

        tableElement.addEventListener('change', function (e) {
            var toggle = e.target.closest('.is-active');
            if (!toggle) return;
            tHerd.post(url, { userId: toggle.dataset.id, field: 'isActive', value: toggle.checked }).then(function (result) {
                if (!result) dataTable.ajax.reload(null, false);
            });
        });
    }

    window.userAccounts = { editableCell: editableCell, activeSwitch: activeSwitch, bindInlineEdit: bindInlineEdit };
})();
