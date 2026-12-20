// 優惠券、活動、廣告三頁共用：清單（DataTables 伺服器分頁、狀態分頁籤、失敗重試）與清單／月曆切換。
// 頁面提供欄位和月曆事件來源；資料有異動時在 window 發出 mkt:changed 事件，清單和月曆會一起重新整理。
// 標記在 Partial/_ViewSwitch.cshtml 與 Partial/_ListCard.cshtml。
(function () {
    'use strict';

    const STATES = {
        active: ['bg-success', '進行中'],
        upcoming: ['bg-warning', '即將開始'],
        ended: ['bg-secondary', '已結束'],
        disabled: ['bg-secondary', '停用']
    };

    const CALENDAR_DEFAULTS = {
        initialView: 'dayGridMonth',
        themeSystem: 'bootstrap5',
        locale: 'zh-tw',
        height: 700,
        displayEventTime: false,
        headerToolbar: { left: 'prev,next today', center: 'title', right: 'dayGridMonth,timeGridWeek,timeGridDay' },
        buttonText: { today: '今天', month: '月', week: '週', day: '日' }
    };

    const warn = text => `<div class="small text-danger"><i class="fa-solid fa-triangle-exclamation me-1"></i>${tHerd.escapeHtml(text)}</div>`;

    function periodText(row) {
        const from = tHerd.escapeHtml(row.start.slice(0, 10));
        if (!row.end) return `${from} 起<div class="small text-muted">永久有效</div>`;
        const range = `<span title="${tHerd.escapeHtml(row.start)} ～ ${tHerd.escapeHtml(row.end)}">${from} ～ ${tHerd.escapeHtml(row.end.slice(0, 10))}</span>`;
        return range + (row.endBeforeStart ? warn('結束早於開始') : '');
    }

    // 三個清單都有的欄位
    const columns = {
        period: { data: null, name: 'start', render: (data, type, row) => periodText(row) },
        state: {
            data: 'state',
            orderable: false,
            render: state => {
                const [color, text] = STATES[state] ?? ['bg-secondary', '—'];
                return `<span class="badge ${color}">${text}</span>`;
            }
        },
        edit: {
            data: 'id',
            orderable: false,
            render: id => `<div class="table-actions"><button type="button" class="btn btn-sm btn-outline-primary js-edit" data-id="${Number(id)}"><i class="fa-solid fa-pen-to-square me-1"></i>編輯</button></div>`
        }
    };

    // options:
    //   label     錯誤訊息用的名稱，例如「活動」
    //   listUrl   清單資料的網址
    //   viewKey   記住清單／月曆選擇的 localStorage 鍵
    //   columns   DataTables 欄位，可排序的欄位用 name 告訴後端
    //   onEdit    點清單的編輯按鈕或月曆事件時呼叫，參數是 id
    //   calendar  FullCalendar 設定（至少要有 events），會蓋過上面的預設值
    function init(options) {
        let currentTab = 'active';
        let calendar = null;

        // 逾時或伺服器錯誤時自動重試一次（查詢是唯讀的，重送沒有副作用）
        function load(data, callback) {
            const order = data.order[0];
            const params = {
                draw: data.draw,
                start: data.start,
                length: data.length,
                tab: currentTab,
                keyword: data.search.value,
                sort: order ? data.columns[order.column].name : '',
                dir: order ? order.dir : ''
            };
            const failed = () => {
                tHerd.error(`${options.label}清單載入失敗，請稍後再試`);
                callback({ draw: data.draw, data: [], recordsTotal: 0, recordsFiltered: 0 });
            };
            // dataType 指定 json：網址錯誤或登入過期拿到網頁時才會走到失敗處理
            const request = retries => $.ajax({ url: options.listUrl, data: params, dataType: 'json', timeout: 10000 })
                .done(json => {
                    if (!json || !json.data) return failed();
                    $.each(json.counts, (name, count) => $(`[data-count="${name}"]`).text(count));
                    callback(json);
                })
                .fail(xhr => {
                    if (retries > 0 && xhr.status !== 400) return request(retries - 1);
                    failed();
                });
            request(1);
        }

        const table = $('#mktTable').DataTable({
            serverSide: true,
            processing: true,
            searchDelay: 400,
            pageLength: 10,
            lengthMenu: [10, 25, 50, 100],
            ajax: load,
            order: [[options.columns.findIndex(c => c.name === 'start'), 'desc']],
            columns: options.columns
        });

        // 刪掉某頁最後一筆後，停在最後一頁而不是空白頁
        table.on('draw', function () {
            const info = table.page.info();
            if (info.page > 0 && info.start >= info.recordsDisplay) table.page('last').draw('page');
        });

        $('#mktTable').on('click', '.js-edit', function () {
            options.onEdit($(this).data('id'));
        });

        function press($buttons, $current) {
            $buttons.removeClass('active').attr('aria-pressed', 'false');
            $current.addClass('active').attr('aria-pressed', 'true');
        }

        $('[data-tab]').on('click', function () {
            currentTab = $(this).data('tab');
            press($('[data-tab]'), $(this));
            table.page('first').draw('page');
        });

        // 按「清除篩選」時分頁籤回到剛進頁面的「進行中」（表格由共用腳本重新整理）
        document.addEventListener('list:clear', function () {
            currentTab = 'active';
            press($('[data-tab]'), $('[data-tab="active"]'));
        });

        // 月曆第一次切過去才建立：FullCalendar 在隱藏的容器裡算不出尺寸
        function createCalendar() {
            return new FullCalendar.Calendar(document.getElementById('calendar'), Object.assign({}, CALENDAR_DEFAULTS, {
                eventClick: info => options.onEdit(info.event.id),
                eventSourceFailure: () => tHerd.error(`${options.label}月曆載入失敗，請稍後再試`)
            }, options.calendar));
        }

        function showView(view) {
            const isCalendar = view === 'calendar';
            press($('[data-view]'), $(`[data-view="${view}"]`));
            $('#listView').toggleClass('d-none', isCalendar);
            $('#calendarView').toggleClass('d-none', !isCalendar);
            if (!isCalendar) {
                table.columns.adjust();
            } else if (calendar) {
                calendar.updateSize();
            } else {
                calendar = createCalendar();
                calendar.render();
            }
            try { localStorage.setItem(options.viewKey, view); } catch (e) { /* 無痕模式等情況不記也沒關係 */ }
        }

        $('[data-view]').on('click', function () { showView($(this).data('view')); });

        $('#jumpToDate').on('change', function () {
            if (this.value && calendar) calendar.gotoDate(this.value);
        });

        window.addEventListener('mkt:changed', function () {
            table.ajax.reload(null, false);
            calendar?.refetchEvents();
        });

        let savedView = null;
        try { savedView = localStorage.getItem(options.viewKey); } catch (e) { /* 讀不到就用清單 */ }
        showView(savedView === 'calendar' ? 'calendar' : 'list');
    }

    window.mktList = { init, warn, columns };
})();
