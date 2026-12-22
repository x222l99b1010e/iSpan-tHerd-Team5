// 即時客服：連到前台 API 的聊天室，一次顯示一位客戶的對話。
// 聊天室不存對話，這裡放在 sessionStorage，重新整理同一個分頁時還看得到
(function () {
    'use strict';

    const $id = id => document.getElementById(id);
    const chat = $id('chat');
    const list = $id('chatList');
    const talk = $id('chatTalk');
    const input = $id('chatInput');
    const send = $id('chatSend');
    const reconnect = $id('btnReconnect');

    const SYSTEM = '系統';
    const STAFF = /\(客服\)$/;
    const PRESENCE = /^(.+) (已連線|已加入聊天室|已離線)$/;
    // 聊天室只對客服說這句；沒收到代表憑證沒被認出來，自己成了一位訪客
    const STAFF_MODE = '已進入客服模式';
    const RETRY_MS = 10000;
    const MAX_MESSAGES = 200;
    const STORE = 'csChat:' + chat.dataset.staff;

    // 對話代號 → { name, online（null 代表還不確定）, unread, time, messages }
    const rooms = load();
    let current = null;
    let connection = null;
    let retryTimer = 0;
    let isStaff = false;

    function load() {
        try {
            const saved = new Map(JSON.parse(sessionStorage.getItem(STORE) || '[]'));
            saved.forEach(room => { if (room.online) room.online = null; });
            return saved;
        } catch (err) {
            return new Map();
        }
    }

    function save() {
        try {
            sessionStorage.setItem(STORE, JSON.stringify([...rooms]));
        } catch (err) {
            console.warn('對話太多，瀏覽器存不下，重新整理後不會保留', err);
        }
    }

    // ---------- 畫面 ----------
    // 客戶與訊息的文字一律用 textContent，不當 HTML
    function element(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;
        return node;
    }

    const isGuest = id => id.startsWith('guest-');
    const presence = room => room.online === null ? '' : room.online ? '在線上' : '已離線';

    function showRooms() {
        const sorted = [...rooms].sort((a, b) => b[1].time - a[1].time);
        list.replaceChildren(...sorted.map(([id, room]) => {
            const button = element('button');
            button.type = 'button';
            button.setAttribute('aria-current', id === current);
            button.append(element('span', 'fw-semibold text-truncate', room.name));
            button.append(room.unread ? element('span', 'badge bg-danger', room.unread) : element('span', 'small text-muted', presence(room)));
            const last = room.messages.at(-1);
            button.append(element('span', 'chat-last', last ? last.text : ''));
            button.addEventListener('click', () => open(id));
            return button;
        }));
        if (!rooms.size) list.append(element('p', 'text-muted small p-3 mb-0', '還沒有客戶。客戶在前台打開客服視窗後會出現在這裡。'));
    }

    function messageNode(message) {
        if (message.kind === 'note') return element('div', 'talk-note', `${message.text}　${clock(message.time)}`);
        const item = element('div', 'talk-item' + (message.kind === 'staff' ? ' is-staff' : ''));
        item.append(element('div', 'talk-meta', `${message.sender}　${clock(message.time)}`), element('div', 'talk-text text-prewrap', message.text));
        return item;
    }

    const clock = time => new Date(time).toLocaleTimeString('zh-TW', { hour: '2-digit', minute: '2-digit', hour12: false });

    function showTalk() {
        const room = rooms.get(current);
        const state = room ? presence(room) : '';
        $id('chatName').textContent = room ? room.name + (state ? `（${state}）` : '') : '請選擇左邊的對話';
        talk.replaceChildren(...(room ? room.messages.map(messageNode) : []));
        talk.scrollTop = talk.scrollHeight;
        // 訪客離線後就換一個代號，訊息送不到了；會員再上線還是同一個
        const gone = !!room && room.online === false && isGuest(current);
        input.disabled = !room || gone;
        input.placeholder = gone ? '訪客已經離線，訊息送不到' : '輸入訊息，Enter 送出、Shift+Enter 換行';
        updateSend();
    }

    const connected = () => !!connection && connection.state === signalR.HubConnectionState.Connected;

    function updateSend() {
        send.disabled = input.disabled || !connected() || !!send.dataset.busy;
    }

    function open(id) {
        current = id;
        rooms.get(id).unread = 0;
        save();
        showRooms();
        showTalk();
        if (!input.disabled) input.focus();
    }

    function showStatus(text, canRetry) {
        $id('chatStatus').textContent = text;
        reconnect.classList.toggle('d-none', !canRetry);
        updateSend();
    }

    // ---------- 收訊息 ----------
    function receive(sender, text, id) {
        if (sender === SYSTEM && !id && text.startsWith(STAFF_MODE)) isStaff = true;
        if (!isStaff) return;
        const kind = sender === SYSTEM ? 'note' : STAFF.test(sender) ? 'staff' : 'customer';
        if (!id) {
            // 沒有對話代號的是聊天室給自己的通知，只有「送不出去」的原因要讓客服看到
            if (kind === 'note' && !PRESENCE.test(text) && !text.startsWith(STAFF_MODE)) tHerd.warn(text);
            return;
        }

        const event = kind === 'note' ? PRESENCE.exec(text) : null;
        const name = event ? event[1] : kind === 'customer' ? sender : '';
        let room = rooms.get(id);
        if (!room) rooms.set(id, room = { name: '客戶', online: null, unread: 0, time: 0, messages: [] });
        if (name) room.name = isGuest(id) ? `${name} ${id.slice(6, 10)}` : name;
        if (event) room.online = event[2] !== '已離線';
        else if (kind === 'customer') room.online = true;

        room.time = Date.now();
        room.messages.push({ kind: kind, sender: kind === 'customer' ? room.name : sender, text: text, time: room.time });
        room.messages.splice(0, room.messages.length - MAX_MESSAGES);
        if (kind === 'customer' && (id !== current || document.hidden)) room.unread++;
        save();
        showRooms();
        if (id === current) showTalk();
    }

    document.addEventListener('visibilitychange', () => {
        const room = rooms.get(current);
        if (document.hidden || !room || !room.unread) return;
        room.unread = 0;
        save();
        showRooms();
    });

    // ---------- 連線 ----------
    async function token() {
        const response = await fetch(chat.dataset.token, { method: 'POST' });
        const data = await response.json().catch(() => ({}));
        if (response.ok && data.token) return data.token;
        const error = new Error(data.message || (response.status === 401 ? '登入已逾時，請重新登入' : '無法取得連線憑證'));
        error.isSetting = true;
        throw error;
    }

    async function connect() {
        clearTimeout(retryTimer);
        showStatus('連線中…', false);
        try {
            await token();
        } catch (error) {
            // 沒有設定或登入逾時，一直重試也不會好
            return error.isSetting ? showStatus(error.message, true) : waitAndRetry();
        }
        try {
            isStaff = false;
            await connection.start();
            await connection.invoke('JoinChat', null);
            if (isStaff) return showStatus('已連線', false);
            await connection.stop();
            showStatus('聊天室沒有認出客服身分，後台和前台 API 的 Jwt 設定要相同，請聯絡系統管理員', true);
        } catch (error) {
            console.error(error);
            waitAndRetry();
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
        connection = new signalR.HubConnectionBuilder().withUrl(chat.dataset.hub, { accessTokenFactory: token }).withAutomaticReconnect().build();
        connection.on('ReceiveMessage', receive);
        connection.onreconnecting(() => showStatus('連線中斷，正在重新連線…', false));
        connection.onreconnected(() => showStatus('已連線', false));
        connection.onclose(() => { if (isStaff) waitAndRetry(); });
        reconnect.addEventListener('click', connect);
        connect();
    }

    // ---------- 送出 ----------
    $id('chatForm').addEventListener('submit', async e => {
        e.preventDefault();
        const text = input.value.trim();
        if (!text || send.disabled) return;
        const id = current;
        if (rooms.get(id).online === false && !await tHerd.confirm({ text: '會員已經離線，現在送出對方看不到，也不會留下來。確定送出？', confirmText: '送出' })) return;

        send.dataset.busy = '1';
        updateSend();
        try {
            await connection.invoke('SendMessage', id, text);
            if (input.value.trim() === text) input.value = '';
        } catch (error) {
            console.error(error);
            tHerd.error('訊息沒有送出去，請稍後再試。輸入的文字還在');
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
