// 即時客服：連到前台 API 的聊天室，左邊是最近的對話、右邊是選到的那一段。對話存在資料庫，重新整理也在
(function () {
    'use strict';

    const $id = id => document.getElementById(id);
    const chat = $id('chat');
    const list = $id('chatList');
    const talk = $id('chatTalk');
    const input = $id('chatInput');
    const send = $id('chatSend');
    const take = $id('chatTake');
    const reconnect = $id('btnReconnect');

    const RETRY_MS = 10000;
    const maxRooms = Number(chat.dataset.maxRooms); // 清單只列最近有說話的這麼多段

    let me = null;         // 自己的員工編號
    let rooms = new Map(); // 對話編號 → 聊天室給的 { sessionId, userId, name, isOnline, waitingCount, lastMessage, lastTime, staffId, staffName, isStaffOnline }
    let messages = [];     // 目前選到的那一段
    let current = null;
    let connection = null;
    let retryTimer = 0;
    let ready = false;   // 可以收發訊息
    let entered = false; // 這次連線成功過，之後斷線才由 onclose 重試

    // ---------- 畫面 ----------
    // 客戶與訊息的文字一律用 textContent，不當 HTML
    function element(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;
        return node;
    }

    const presence = room => room.isOnline ? '在線上' : '已離線';
    const isTakenByOther = room => room.staffId !== null && room.staffId !== me;

    function handlerNode(room) {
        if (room.staffId === null) return element('span', 'badge bg-warning', '還沒有人接');
        if (!isTakenByOther(room)) return element('span', 'badge bg-info', '由我處理');
        return element('span', 'badge bg-secondary', `${room.staffName}處理${room.isStaffOnline ? '中' : '（不在線上）'}`);
    }

    function timeText(value) {
        const time = new Date(value);
        const clock = time.toLocaleTimeString('zh-TW', { hour: '2-digit', minute: '2-digit', hour12: false });
        return time.toDateString() === new Date().toDateString() ? clock : `${time.getMonth() + 1}/${time.getDate()} ${clock}`;
    }

    function showRooms() {
        const sorted = [...rooms.values()].sort((a, b) => new Date(b.lastTime) - new Date(a.lastTime) || b.sessionId - a.sessionId);
        list.replaceChildren(...sorted.map(room => {
            const button = element('button');
            button.type = 'button';
            button.setAttribute('aria-current', room.sessionId === current);
            button.append(element('span', 'fw-semibold text-truncate', room.name));
            button.append(room.waitingCount ? element('span', 'badge bg-danger', room.waitingCount) : element('span', 'small text-muted', presence(room)));
            button.append(element('span', 'chat-last', `${timeText(room.lastTime)}　${room.lastMessage || ''}`));
            const handler = element('span', 'chat-handler');
            handler.append(handlerNode(room));
            button.append(handler);
            button.addEventListener('click', () => open(room.sessionId));
            return button;
        }));
        if (!rooms.size) list.append(element('p', 'text-muted small p-3 mb-0', ready ? '還沒有客戶留言。客戶在前台的即時客服送出訊息後會出現在這裡。' : '連線後會列出最近的對話'));
        else if (rooms.size >= maxRooms) list.append(element('p', 'text-muted small p-3 mb-0', `只列最近有說話的 ${maxRooms} 段對話，更早的不在清單上。`));
    }

    function messageNode(message) {
        const item = element('div', 'talk-item' + (message.isStaff ? ' is-staff' : ''));
        const sender = message.isStaff ? message.staffName || '客服' : rooms.get(current).name;
        item.append(element('div', 'talk-meta', `${sender}　${timeText(message.createdDate)}`), element('div', 'talk-text text-prewrap', message.text));
        return item;
    }

    function showHead() {
        const room = rooms.get(current);
        $id('chatName').textContent = room ? `${room.name}（${presence(room)}）` : '請選擇左邊的對話';
        $id('chatHandler').replaceChildren(...room ? [handlerNode(room)] : []);
        take.classList.toggle('d-none', !room || room.staffId === me);
        take.textContent = room && isTakenByOther(room) ? '改由我接' : '我來接';
        input.disabled = !room;
        updateSend();
    }

    function showTalk() {
        showHead();
        talk.replaceChildren(...messages.map(messageNode));
        talk.scrollTop = talk.scrollHeight;
    }

    function updateSend() {
        send.disabled = input.disabled || !ready || !!send.dataset.busy;
        take.disabled = !ready;
    }

    function showStatus(text, canRetry) {
        $id('chatStatus').textContent = text;
        reconnect.classList.toggle('d-none', !canRetry);
        updateSend();
    }

    // ---------- 聊天室 ----------
    async function call(method, ...args) {
        const result = await connection.invoke(method, ...args);
        if (result.success) return result.data;
        throw Object.assign(new Error(result.message), { isExpected: true });
    }

    async function open(id) {
        current = id;
        messages = [];
        showRooms();
        showTalk();
        await loadMessages();
        input.focus();
    }

    async function loadMessages() {
        const id = current;
        try {
            const loaded = await call('Read', id);
            if (id !== current) return;
            // 讀取期間可能又收到新訊息
            const known = new Set(loaded.map(m => m.messageId));
            messages = [...loaded, ...messages.filter(m => !known.has(m.messageId))].sort((a, b) => a.messageId - b.messageId);
            showTalk();
        } catch (error) {
            console.error(error);
            if (id === current) tHerd.error(error.isExpected ? error.message : '對話讀取失敗，請再點一次');
        }
    }

    // 換人處理時只有對話、沒有訊息
    function receive(room, message) {
        const before = rooms.get(room.sessionId);
        if (before && before.staffId === me && isTakenByOther(room)) tHerd.toast(`${room.staffName}接手了和「${room.name}」的對話`, 'info');
        rooms.set(room.sessionId, room);
        showRooms();
        if (room.sessionId !== current) return;
        if (!message) return showHead();
        if (!messages.some(m => m.messageId === message.messageId)) messages.push(message);
        showTalk();
    }

    function changeOnline(id, isOnline) {
        const room = rooms.get(id);
        if (!room) return;
        room.isOnline = isOnline;
        showRooms();
        if (id === current) showHead();
    }

    function changeColleague(staffId, isOnline) {
        rooms.forEach(room => { if (room.staffId === staffId) room.isStaffOnline = isOnline; });
        showRooms();
        showHead();
    }

    // 連上之後（含自動重連）重新拿一次清單，離線期間的留言才看得到
    async function enter() {
        const opened = await call('OpenStaff');
        me = opened.staffId;
        rooms = new Map(opened.rooms.map(room => [room.sessionId, room]));
        ready = entered = true;
        if (!rooms.has(current)) current = null;
        showStatus('已連線', false);
        showRooms();
        if (current) await loadMessages();
        else showTalk();
    }

    // ---------- 連線 ----------
    async function token() {
        const response = await fetch(chat.dataset.token, { method: 'POST', headers: tHerd.automatic });
        const data = await response.json().catch(() => ({}));
        if (response.ok && data.token) return data.token;
        const error = new Error(data.message || (response.status === 401 ? '登入已逾時，請重新登入' : '無法取得連線憑證'));
        error.isSetting = true;
        throw error;
    }

    async function connect() {
        clearTimeout(retryTimer);
        entered = false;
        showStatus('連線中…', false);
        try {
            await token();
        } catch (error) {
            // 沒有設定或登入逾時，一直重試也不會好
            return error.isSetting ? showStatus(error.message, true) : waitAndRetry();
        }
        try {
            await connection.start();
            await enter();
        } catch (error) {
            console.error(error);
            await connection.stop();
            if (error.isExpected) showStatus(error.message, true);
            else waitAndRetry();
        }
    }

    function waitAndRetry() {
        showStatus('連不上聊天室，10 秒後再試一次', true);
        retryTimer = setTimeout(connect, RETRY_MS);
    }

    function init() {
        showRooms();
        showTalk();
        if (!chat.dataset.hub) return showStatus('還沒有設定聊天室網址（CustomerChat:HubUrl），請聯絡系統管理員', false);
        if (!window.signalR) return showStatus('聊天室元件載入失敗，請檢查網路後重新整理', false);

        // 每次連線（含自動重連）都拿新的憑證
        connection = new signalR.HubConnectionBuilder()
            .withUrl(chat.dataset.hub, { accessTokenFactory: token })
            .withAutomaticReconnect()
            .configureLogging(signalR.LogLevel.Warning) // 預設會把帶著登入憑證的網址印在主控台
            .build();
        connection.on('RoomChanged', receive);
        connection.on('RoomOnlineChanged', changeOnline);
        connection.on('ColleagueOnlineChanged', changeColleague);
        connection.onreconnecting(() => {
            ready = false;
            showStatus('連線中斷，正在重新連線…', false);
        });
        connection.onreconnected(() => enter().catch(error => {
            console.error(error);
            connection.stop();
        }));
        connection.onclose(() => {
            ready = false;
            if (entered) waitAndRetry();
        });
        reconnect.addEventListener('click', connect);
        connect();
    }

    // ---------- 接手與送出 ----------
    // 帶著畫面上看到的處理人一起送，按下去之前已經換人的話聊天室會擋下來
    take.addEventListener('click', async () => {
        const { sessionId, staffId, staffName } = rooms.get(current);
        if (isTakenByOther({ staffId }) && !await tHerd.confirm({ text: `這段對話由${staffName}處理，確定要改由您接手？`, confirmText: '改由我接' })) return;
        try {
            receive(await call('Take', sessionId, staffId), null);
            input.focus();
        } catch (error) {
            console.error(error);
            tHerd.error(error.isExpected ? error.message : '沒有接到這段對話，請稍後再試');
        }
    });

    $id('chatForm').addEventListener('submit', async e => {
        e.preventDefault();
        const text = input.value.trim();
        if (!text || send.disabled) return;
        const room = rooms.get(current);
        const notices = [];
        if (isTakenByOther(room)) notices.push(`這段對話由${room.staffName}處理，送出後改由您接手。`);
        if (!room.isOnline && !room.userId) notices.push('這位訪客已經離線，對方可能不會再看到回覆。');
        if (notices.length && !await tHerd.confirm({ text: [...notices, '確定送出？'].join('\n'), confirmText: '送出' })) return;

        send.dataset.busy = '1';
        updateSend();
        try {
            const replied = await call('Reply', room.sessionId, room.staffId, text);
            if (input.value.trim() === text) input.value = '';
            receive(replied.room, replied.message);
        } catch (error) {
            console.error(error);
            tHerd.error(`${error.isExpected ? error.message : '訊息沒有送出去，請稍後再試'}。輸入的文字還在`);
        } finally {
            delete send.dataset.busy;
            updateSend();
        }
    });

    // 輸入法選字時按的 Enter 不送出
    input.addEventListener('keydown', e => {
        if (e.key !== 'Enter' || e.shiftKey || e.isComposing) return;
        e.preventDefault();
        $id('chatForm').requestSubmit();
    });

    init();
})();
