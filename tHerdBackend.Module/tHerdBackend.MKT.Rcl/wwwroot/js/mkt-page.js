// 活動、優惠券、廣告三頁共用（版面在 Views/Shared/_MktPage）：清單、月曆、新增、修改、刪除。
//   initMktPage({ name, viewKey, url: { list, events, form, remove }, columns, actions, size, onForm })
//     name     資料的名稱，例如「活動」
//     viewKey  記住上次用清單或月曆的 localStorage 鍵
//     columns  操作欄以外的欄位；共用的欄位在 mktColumns
//     actions  編輯、刪除以外的動作：[{ action, text, icon, run(row) }]
//     onForm   表單視窗打開後的處理
const mktColumns = {
    period: {
        data: 'startDate',
        render: (start, type, row) => {
            if (type !== 'display') return start;
            const from = tHerd.cell.date(start, type);
            if (!row.endDate) return `${from} 起<div class="small text-muted">沒有結束日</div>`;
            return `<span title="${tHerd.cell.dateTime(start, type)} ～ ${tHerd.cell.dateTime(row.endDate, type)}">${from} ～ ${tHerd.cell.date(row.endDate, type)}</span>`;
        }
    },
    state: {
        data: 'state', orderable: false,
        render: state => {
            const [color, text] = { active: ['success', '進行中'], upcoming: ['warning', '即將開始'], ended: ['secondary', '已結束'], disabled: ['secondary', '停用'] }[state];
            return `<span class="badge bg-${color}">${text}</span>`;
        }
    }
};

function initMktPage(options) {
    'use strict';
    const { name, url } = options;
    const extra = options.actions || [];

    const table = tHerd.queryTable('#mktTable', url.list, { tab: '#tab', keyword: '#keyword' }, {
        order: [[options.columns.findIndex(c => c.data === 'startDate'), 'desc']],
        columns: [...options.columns, { data: null, orderable: false, render: tHerd.cell.buttons(['edit', ...extra, 'remove']) }]
    });
    let calendar = null;

    function refresh(result) {
        if (result.message.includes('\n')) tHerd.warn(result.message, '已儲存'); else tHerd.toast(result.message);
        table.ajax.reload(null, false);
        if (calendar) calendar.refetchEvents();
    }

    function openForm(id) {
        tHerd.dialog({
            title: (id ? '修改' : '新增') + name,
            size: 'lg',
            url: url.form + (id ? '?id=' + id : ''),
            onReady: options.onForm,
            onSaved: refresh
        });
    }

    document.getElementById('btnCreate').addEventListener('click', () => openForm());
    tHerd.rowActions('#mktTable', Object.assign({
        edit: row => openForm(row.id),
        remove: async (row, button) => {
            const ok = await tHerd.confirm({ text: `刪除${name}「${row.name}」？刪除後無法復原`, confirmText: '刪除', danger: true });
            const result = ok && await tHerd.post(url.remove, { id: row.id }, { button: button });
            if (result) refresh(result);
        }
    }, Object.fromEntries(extra.map(item => [item.action, item.run]))));

    // ---------- 月曆 ----------
    // 第一次切過去才建立：FullCalendar 在隱藏的容器裡算不出尺寸
    function createCalendar() {
        const box = document.getElementById('calendar');
        const created = new FullCalendar.Calendar(box, {
            locale: 'zh-tw',
            themeSystem: 'bootstrap5',
            initialView: 'dayGridMonth',
            height: 'auto',
            dayMaxEvents: 6,
            // 期間短的排上面：長期活動每天都有，排前面會把限時的擠進「還有 N 筆」
            eventOrder: 'duration,start,title',
            moreLinkText: count => `還有 ${count} 筆`,
            headerToolbar: { left: 'prev,next today', center: 'title', right: 'dayGridMonth,dayGridWeek' },
            buttonText: { today: '今天', month: '月', week: '週' },
            events: url.events,
            eventClassNames: info => 'is-' + info.event.extendedProps.state,
            eventDidMount: info => { info.el.title = info.event.title; },
            eventClick: info => openForm(info.event.id),
            eventSourceFailure: () => tHerd.error(`${name}月曆讀取失敗，請稍後再試`)
        });
        created.render();
        return created;
    }

    function showView(view) {
        const isCalendar = view === 'calendar';
        document.querySelectorAll('[data-view]').forEach(button => {
            const on = button.dataset.view === view;
            button.classList.toggle('active', on);
            button.setAttribute('aria-pressed', on);
        });
        document.getElementById('listView').classList.toggle('d-none', isCalendar);
        document.getElementById('calendarView').classList.toggle('d-none', !isCalendar);
        if (!isCalendar) table.columns.adjust();
        else if (calendar) calendar.updateSize();
        else calendar = createCalendar();
        try { localStorage.setItem(options.viewKey, view); } catch (e) { /* 瀏覽器不給存時，下次就從清單開始 */ }
    }
    document.querySelectorAll('[data-view]').forEach(button => button.addEventListener('click', () => showView(button.dataset.view)));
    document.getElementById('jumpToDate').addEventListener('change', e => { if (e.target.value) calendar.gotoDate(e.target.value); });

    // 網址帶了查詢條件（從別頁連過來）時一定用清單，不然看不到查詢結果
    const query = new URLSearchParams(location.search);
    let saved = null;
    try { saved = query.has('keyword') || query.has('tab') ? 'list' : localStorage.getItem(options.viewKey); } catch (e) { /* 讀不到就用清單 */ }
    showView(saved === 'calendar' ? 'calendar' : 'list');
}
