// FAQ、FAQ 分類、關鍵字三個清單共用：伺服器分頁（失敗重試一次）、勾選、單筆與批次刪除
(function () {
    'use strict';

    const esc = value => tHerd.escapeHtml(value ?? '');

    const columns = {
        check: {
            data: 'id', orderable: false, className: 'text-center', width: '36px',
            render: id => `<input type="checkbox" class="js-row-check" value="${Number(id)}" />`
        },
        // 開關；title 供讀屏軟體辨識
        toggle: {
            data: 'active', orderable: false, className: 'text-center', width: '60px',
            render: (active, type, row) =>
                `<div class="form-check form-switch m-0 d-inline-flex"><input class="form-check-input js-toggle-active" type="checkbox" data-id="${Number(row.id)}" ${active ? 'checked' : ''} aria-label="切換啟用狀態" /></div>`
        }
    };

    // 編輯、檢視、刪除按鈕；base 是控制器網址，label 是刪除確認框顯示的名稱欄位
    function actions(base, label) {
        return {
            data: 'id', orderable: false, className: 'text-nowrap',
            render: (id, type, row) => `<div class="table-actions">
                <a href="${base}/Edit/${Number(id)}" class="btn btn-sm btn-outline-primary"><i class="fa-solid fa-pen-to-square me-1"></i>編輯</a>
                <a href="${base}/Details/${Number(id)}" class="btn btn-sm btn-outline-secondary"><i class="fa-solid fa-eye me-1"></i>檢視</a>
                <button type="button" class="btn btn-sm btn-outline-danger js-delete-btn" data-id="${Number(id)}" data-title="${esc(row[label])}"><i class="fa-solid fa-trash-can me-1"></i>刪除</button></div>`
        };
    }

    // options: table（選擇器）、base（控制器網址）、label（錯誤訊息用的名稱）、columns、order
    // columns 裡可排序的欄位用 name 告訴後端；deleteNote 是刪除確認框要多提醒的一句話
    function init(options) {
        const $table = $(options.table);
        const $checkAll = $('#chkAll');
        const $deleteSelected = $('#btnDeleteSelected');

        // 查詢是唯讀的，逾時或伺服器錯誤時自動重試一次
        function load(data, callback) {
            const order = data.order[0];
            const params = {
                draw: data.draw,
                start: data.start,
                length: data.length,
                keyword: data.search.value,
                sort: order ? data.columns[order.column].name : '',
                dir: order ? order.dir : ''
            };
            const failed = () => {
                tHerd.error(`${options.label}清單載入失敗，請稍後再試`);
                callback({ draw: data.draw, data: [], recordsTotal: 0, recordsFiltered: 0 });
            };
            const request = retries => $.ajax({ url: `${options.base}/GetList`, data: params, dataType: 'json', timeout: 10000 })
                .done(json => json && json.data ? callback(json) : failed())
                .fail(xhr => retries > 0 && xhr.status !== 400 ? request(retries - 1) : failed());
            request(1);
        }

        const table = new DataTable(options.table, {
            serverSide: true,
            processing: true,
            searchDelay: 400,
            pageLength: 10,
            lengthMenu: [10, 25, 50, 100],
            ajax: load,
            order: options.order,
            columns: options.columns
        });

        function selected() {
            return $table.find('.js-row-check:checked').map((i, box) => box.value).get();
        }

        function refreshBulk() {
            const total = $table.find('.js-row-check').length;
            const checked = selected().length;
            $checkAll.prop('checked', total > 0 && checked === total)
                .prop('indeterminate', checked > 0 && checked < total);
            $deleteSelected.prop('disabled', checked === 0);
        }

        // 刪掉某頁最後一筆後，停在最後一頁而不是空白頁
        table.on('draw', function () {
            const info = table.page.info();
            if (info.page > 0 && info.start >= info.recordsDisplay) table.page('last').draw('page');
            refreshBulk();
        });

        $checkAll.on('change', function () {
            $table.find('.js-row-check').prop('checked', this.checked);
            refreshBulk();
        });
        $table.on('change', '.js-row-check', refreshBulk);

        function confirmDelete(html) {
            const note = options.deleteNote ? `<br />${esc(options.deleteNote)}` : '';
            return Swal.fire({
                title: '確定要刪除嗎？', html: html + note, icon: 'warning',
                showCancelButton: true, confirmButtonText: '是的，刪除', cancelButtonText: '取消',
                reverseButtons: true, focusCancel: true
            });
        }

        // 刪除是寫入動作，不自動重試
        function send(action, data) {
            $.ajax({ url: `${options.base}/${action}`, type: 'POST', data: data, traditional: true, timeout: 15000 })
                .done(res => {
                    if (!res || res.ok !== true) {
                        Swal.fire({ title: '刪除失敗', text: res?.message ?? '請稍後再試', icon: 'error' });
                        return;
                    }
                    Swal.fire({ title: '已刪除', icon: 'success', timer: 1200, showConfirmButton: false });
                    table.ajax.reload(null, false);
                })
                .fail(() => Swal.fire({ title: '刪除失敗', text: '請重新整理頁面確認結果', icon: 'error' }));
        }

        $table.on('click', '.js-delete-btn', function () {
            const id = $(this).data('id');
            confirmDelete(`你將刪除 <b>${esc($(this).attr('data-title'))}</b>。此動作無法復原！`)
                .then(r => { if (r.isConfirmed) send('DeleteAjax', { id: id }); });
        });

        $deleteSelected.on('click', function () {
            const ids = selected();
            if (ids.length === 0) return;
            confirmDelete(`將刪除 <b>${ids.length}</b> 筆${esc(options.label)}，確定？`)
                .then(r => { if (r.isConfirmed) send('DeleteManyAjax', { ids: ids }); });
        });

        // 開關：失敗時改回原狀
        $table.on('change', '.js-toggle-active', function () {
            const $box = $(this);
            const isActive = $box.is(':checked');
            const revert = () => {
                $box.prop('checked', !isActive);
                Swal.fire({ title: '切換失敗', icon: 'error' });
            };
            $box.prop('disabled', true);
            $.ajax({ url: `${options.base}/ToggleActive`, type: 'POST', data: { id: $box.data('id'), isActive: isActive }, timeout: 10000 })
                .done(res => { if (!res || res.ok !== true) revert(); })
                .fail(revert)
                .always(() => $box.prop('disabled', false));
        });

        return table;
    }

    window.csList = { init, actions, columns, esc };
})();
