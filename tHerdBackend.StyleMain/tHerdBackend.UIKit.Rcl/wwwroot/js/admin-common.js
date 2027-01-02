// 後台共用腳本（由 _AdminLayout 載入）
// window.tHerd：各頁共用的小工具（編碼、通知、確認），不要在頁面裡各寫一份
(function () {
    'use strict';

    var tHerd = window.tHerd = window.tHerd || {};

    // ---------- 側欄 ----------
    // 目前模組由伺服器端展開；窄螢幕的側欄是小圖示，展開的子選單會蓋住內容，所以收起。
    // 目前項目在畫面外時，把側欄捲到看得到的位置
    (function () {
        var sidebar = document.getElementById('accordionSidebar');
        if (!sidebar) return;
        if (window.innerWidth < 768) {
            sidebar.querySelectorAll('.collapse.show').forEach(function (panel) {
                panel.classList.remove('show');
                var link = sidebar.querySelector('[href="#' + panel.id + '"]');
                if (link) {
                    link.classList.add('collapsed');
                    link.setAttribute('aria-expanded', 'false');
                }
            });
        }

        // 手機：選單鈕開關側欄，點側欄以外的地方或按 Esc 收起
        var toggle = document.getElementById('menuToggle');
        function openMenu(open) {
            sidebar.classList.toggle('is-open', open);
            toggle.setAttribute('aria-expanded', String(open));
        }
        if (toggle) {
            toggle.addEventListener('click', function () { openMenu(!sidebar.classList.contains('is-open')); });
            document.addEventListener('click', function (e) {
                if (sidebar.classList.contains('is-open') && !sidebar.contains(e.target) && !toggle.contains(e.target)) openMenu(false);
            });
            document.addEventListener('keydown', function (e) {
                if (e.key !== 'Escape' || !sidebar.classList.contains('is-open')) return;
                openMenu(false);
                toggle.focus();
            });
        }
        if (window.innerWidth < 768) return;

        var active = sidebar.querySelector('.collapse.show .collapse-item.active');
        if (active) {
            var overflow = active.getBoundingClientRect().bottom - sidebar.getBoundingClientRect().bottom;
            if (overflow > 0) sidebar.scrollTop += overflow + 16;
        }
    })();

    // ---------- HTML 編碼 ----------
    // 用字串組 HTML 時，資料欄位一律先經過這裡（開發規範 3.3）
    var htmlMap = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;', '`': '&#96;' };
    tHerd.escapeHtml = function (value) {
        return String(value === null || value === undefined ? '' : value)
            .replace(/[&<>"'`]/g, function (c) { return htmlMap[c]; });
    };

    // 金額：NT$1,234，有小數才顯示小數（後端用 ToMoney()）
    tHerd.money = function (value) {
        var amount = Number(value);
        return (amount < 0 ? '-' : '') + 'NT$' + Math.abs(amount).toLocaleString('zh-TW', { maximumFractionDigits: 2 });
    };

    // ---------- 通知與確認（SweetAlert2） ----------
    // 已經開著對話框時，訊息要放進（最上面那個）對話框裡：Bootstrap 會把焦點留在對話框內，放在外面會搶不到鍵盤焦點
    function popupTarget() {
        var opened = Array.prototype.slice.call(document.querySelectorAll('.modal.show'));
        return opened.sort(function (a, b) { return a.style.zIndex - b.style.zIndex; }).pop() || 'body';
    }

    // 訊息一律當文字顯示，不當 HTML
    function notify(icon, title, text) {
        return Swal.fire({ target: popupTarget(), icon: icon, titleText: title, text: text || '', confirmButtonText: '確定', customClass: { htmlContainer: 'swal-pre' } });
    }
    tHerd.success = function (text, title) { return notify('success', title || '操作成功', text); };
    tHerd.error = function (text, title) { return notify('error', title || '操作失敗', text); };
    tHerd.warn = function (text, title) { return notify('warning', title || '請注意', text); };

    // 不用按確定的提示：畫面已經看得出結果的小動作用這個
    tHerd.toast = function (text, icon) {
        return Swal.fire({ toast: true, position: 'top-end', icon: icon || 'success', titleText: text, showConfirmButton: false, timer: 3000 });
    };

    // 存檔、停用這類動作的結果：一句話用提示；多行代表有要看清楚的內容，要按確定
    tHerd.done = function (message) {
        return message.indexOf('\n') === -1 ? tHerd.toast(message) : notify('info', '已完成', message);
    };

    function ask(o, extra) {
        return Swal.fire(Object.assign({
            target: popupTarget(),
            icon: 'warning',
            titleText: o.title || '請確認',
            text: o.text || '',
            showCancelButton: true,
            confirmButtonText: o.confirmText || '確定',
            cancelButtonText: '取消',
            focusCancel: !!o.danger,
            customClass: { htmlContainer: 'swal-pre', confirmButton: o.danger ? 'swal-danger' : '' }
        }, extra));
    }

    // tHerd.confirm({ title, text, confirmText, danger }) → Promise<boolean>
    tHerd.confirm = function (options) {
        return ask(typeof options === 'string' ? { text: options } : (options || {})).then(function (result) { return result.isConfirmed; });
    };

    // 一組單選，放在確認視窗的輸入框上面
    function choiceGroup(label, choices) {
        var group = document.createElement('fieldset');
        var legend = document.createElement('legend');
        group.className = 'swal-choices';
        legend.textContent = label;
        group.append(legend);
        choices.forEach(function (choice) {
            var row = document.createElement('label');
            var input = document.createElement('input');
            var text = document.createElement('span');
            var note = document.createElement('small');
            input.type = 'radio';
            input.name = 'swalChoice';
            input.value = choice.value;
            input.className = 'form-check-input';
            text.textContent = choice.text;
            note.textContent = choice.note || '';
            text.append(note);
            row.append(input, text);
            group.append(row);
        });
        group.addEventListener('change', function () { Swal.resetValidationMessage(); });
        return group;
    }

    // 確認的同時要寫原因，沒有寫不能送出。有給 choices 時，要先選一項
    // tHerd.askReason({ title, text, choiceLabel, choices: [{ value, text, note }], label, placeholder, maxLength, confirmText, danger })
    // → Promise<{ reason, choice } | null>，取消是 null
    tHerd.askReason = function (options) {
        var choices = options.choices && options.choices.length ? choiceGroup(options.choiceLabel, options.choices) : null;
        function chosen() {
            var input = choices && choices.querySelector('input:checked');
            return input ? input.value : null;
        }
        return ask(options, {
            // 多了單選會超出畫面，不放圖示
            icon: choices ? undefined : 'warning',
            didOpen: function (popup) { if (choices) popup.querySelector('.swal2-input-label').before(choices); },
            input: 'textarea',
            inputLabel: options.label || '原因',
            inputPlaceholder: options.placeholder || '',
            inputAttributes: options.maxLength ? { maxlength: options.maxLength } : {},
            inputValidator: function (value) {
                if (choices && !chosen()) return '請選擇' + options.choiceLabel;
                return value.trim() ? null : '請寫下原因';
            }
        }).then(function (result) { return result.isConfirmed ? { reason: result.value.trim(), choice: chosen() } : null; });
    };

    // 只顯示一次的密碼之類：放在唯讀欄位裡，按「複製」帶到剪貼簿
    tHerd.showSecret = function (title, value) {
        return Swal.fire({
            target: popupTarget(),
            icon: 'success',
            titleText: title,
            input: 'text',
            inputValue: value || '',
            inputAttributes: { readonly: 'readonly' },
            confirmButtonText: '複製並關閉',
            showCancelButton: true,
            cancelButtonText: '關閉',
            allowOutsideClick: false,
            allowEscapeKey: false
        }).then(function (result) {
            if (result.isConfirmed && navigator.clipboard) return navigator.clipboard.writeText(value || '');
        });
    };

    // <form data-confirm="訊息"> 或 <button type="submit" data-confirm="訊息">：按下送出先確認
    // 不是刪除類的動作加 data-confirm-safe，確認鈕用主色而不是紅色
    document.addEventListener('submit', function (e) {
        var form = e.target;
        var submitter = e.submitter;
        var message = (submitter && submitter.getAttribute('data-confirm')) || form.getAttribute('data-confirm');
        if (!message || form.dataset.confirmed === '1') return;

        e.preventDefault();
        e.stopImmediatePropagation();
        tHerd.confirm({ text: message, danger: !(submitter && submitter.hasAttribute('data-confirm-safe')) }).then(function (ok) {
            if (!ok) return;
            form.dataset.confirmed = '1';
            if (form.requestSubmit) form.requestSubmit(submitter || undefined);
            else form.submit();
            delete form.dataset.confirmed;
        });
    }, true);

    // <form data-no-enter>：在欄位裡按 Enter 不送出，一定要按按鈕。
    // 用在第一顆送出按鈕不是一般的「儲存」的表單（駁回、結案）
    // 真的按下 Enter；中文輸入法選字用的那一下不算（Safari 只看得出 keyCode 229）
    tHerd.isEnter = function (e) { return e.key === 'Enter' && !e.isComposing && e.keyCode !== 229; };

    document.addEventListener('keydown', function (e) {
        if (e.key === 'Enter' && e.target.matches('form[data-no-enter] input')) e.preventDefault();
    });

    // ---------- 背景請求 ----------
    // 同網域的請求在這裡統一處理，頁面不用各自寫：
    // 1. 寫入請求補防偽 token（後台全站驗防偽，見 Program.cs）；頁面自己帶了就不重複加
    // 2. 標示是背景請求，登入逾時時後端回 401，而不是轉到登入頁、讓呼叫端拿到一頁 HTML
    // 3. 收到 401 時說明登入已逾時。先問過再離開，畫面上還沒存的內容才來得及複製
    var tokenMeta = document.querySelector('meta[name="csrf-token"]');
    var csrfToken = tokenMeta ? tokenMeta.getAttribute('content') : '';
    var TOKEN_HEADER = 'RequestVerificationToken';
    var AJAX_HEADER = 'X-Requested-With';
    var sessionExpiredShown = false;

    function isSameOrigin(url) {
        try {
            return new URL(url, location.href).origin === location.origin;
        } catch (err) {
            return false;
        }
    }

    function needsToken(method, url) {
        return !!csrfToken && !/^(GET|HEAD|OPTIONS|TRACE)$/i.test(method || 'GET') && isSameOrigin(url);
    }

    function showSessionExpired() {
        if (sessionExpiredShown) return;
        sessionExpiredShown = true;
        Swal.fire({
            target: popupTarget(),
            icon: 'warning',
            titleText: '登入已逾時',
            text: '請重新登入。這一頁還沒存檔的內容，重新登入後不會保留，需要的話先複製下來。',
            confirmButtonText: '重新登入',
            showCancelButton: true,
            cancelButtonText: '先留在這頁'
        }).then(function (result) {
            sessionExpiredShown = false;
            if (result.isConfirmed) {
                location.assign('/Identity/Account/AdminLogin?returnUrl=' + encodeURIComponent(location.pathname + location.search));
            }
        });
    }

    var originalFetch = window.fetch;
    if (originalFetch) {
        window.fetch = function (input, init) {
            var isRequest = typeof Request !== 'undefined' && input instanceof Request;
            var method = (init && init.method) || (isRequest ? input.method : 'GET');
            var url = isRequest ? input.url : String(input);
            if (!isSameOrigin(url)) return originalFetch.call(this, input, init);

            var headers = new Headers((init && init.headers) || (isRequest ? input.headers : undefined));
            if (!headers.has(AJAX_HEADER)) headers.set(AJAX_HEADER, 'XMLHttpRequest');
            if (needsToken(method, url) && !headers.has(TOKEN_HEADER)) headers.set(TOKEN_HEADER, csrfToken);
            return originalFetch.call(this, input, Object.assign({}, init, { headers: headers })).then(function (response) {
                if (response.status === 401) showSessionExpired();
                return response;
            });
        };
    }

    // 網頁自己定時送的請求加上這個標頭，不算有人在使用，登入期限不會一直往後延
    tHerd.automatic = { 'X-Automatic': '1' };

    // tHerd.post(網址, 資料, { button, form, errorTitle })：送出寫入請求。
    // 資料可以是 FormData 或一般物件；button 送出期間停用，避免連按送兩次；
    // 有給 form 時，後端指出是哪一欄的錯誤會標在該欄位下方。
    // 成功回傳後端的 JSON；失敗時顯示後端的訊息並回傳 null，呼叫端只要判斷有沒有拿到結果
    tHerd.post = function (url, data, options) {
        var o = options || {};
        if (o.button) {
            if (o.button.disabled) return Promise.resolve(null);
            o.button.disabled = true;
        }
        return window.fetch(url, { method: 'POST', body: toFormData(data) })
            .then(function (response) {
                return response.json().catch(function () { return null; }).then(function (json) {
                    if (response.ok && json && json.ok !== false && json.success !== false) return json;
                    if (response.status !== 401 && !(o.form && json && markErrors(o.form, json.errors))) {
                        tHerd.error((json && json.message) || '系統暫時無法處理，請稍後再試', o.errorTitle);
                    }
                    return null;
                });
            }, function () {
                tHerd.error('無法連線到伺服器，請檢查網路後再試', o.errorTitle);
                return null;
            })
            .finally(function () {
                if (o.button) o.button.disabled = false;
            });
    };

    // 把後端的欄位錯誤標在表單上；每一個錯誤都找得到欄位才回傳 true，否則由呼叫端顯示完整訊息
    function markErrors(form, errors) {
        form.querySelectorAll('.input-validation-error').forEach(function (field) { field.classList.remove('input-validation-error'); });
        form.querySelectorAll('[data-valmsg-for]').forEach(function (slot) {
            slot.textContent = '';
            slot.classList.remove('field-validation-error');
        });
        if (!errors || !errors.length) return false;

        var first = null;
        var firstSlot = null;
        var placed = errors.filter(function (error) {
            var slot = form.querySelector('[data-valmsg-for="' + CSS.escape(error.field) + '"]');
            if (!slot) return false;
            slot.textContent = error.message;
            slot.classList.add('field-validation-error');
            firstSlot = firstSlot || slot;
            var field = form.elements[error.field];
            if (field && field.classList) {
                field.classList.add('input-validation-error');
                first = first || field;
            }
            return true;
        });
        if (first) first.focus();
        else if (firstSlot) firstSlot.scrollIntoView({ block: 'center' });
        return placed.length === errors.length;
    }

    // 讀取失敗：後端有寫原因就照著顯示，沒有才用預設的說明
    function showFailure(response, fallback) {
        return response.json().catch(function () { return null; }).then(function (json) {
            tHerd.error((json && json.message) || fallback);
        });
    }

    // tHerd.download(網址, { button })：下載後端產生的檔案。後端回錯誤訊息時顯示訊息，畫面留在原處
    tHerd.download = function (url, options) {
        var button = options && options.button;
        if (button) {
            if (button.disabled) return Promise.resolve(false);
            button.disabled = true;
        }
        return window.fetch(url).then(function (response) {
            if (response.status === 401) return false;
            if (!response.ok) return showFailure(response, '檔案產生失敗，請稍後再試').then(function () { return false; });
            return response.blob().then(function (blob) {
                var link = document.createElement('a');
                link.href = URL.createObjectURL(blob);
                link.download = fileNameOf(response.headers.get('Content-Disposition'));
                link.click();
                setTimeout(function () { URL.revokeObjectURL(link.href); }, 60000);
                return true;
            });
        }, function () {
            tHerd.error('無法連線到伺服器，請檢查網路後再試');
            return false;
        }).finally(function () {
            if (button) button.disabled = false;
        });
    };

    function fileNameOf(header) {
        var encoded = /filename\*=UTF-8''([^;]+)/i.exec(header || '');
        if (encoded) return decodeURIComponent(encoded[1]);
        var plain = /filename="?([^";]+)"?/i.exec(header || '');
        return plain ? plain[1] : 'download';
    }

    // ---------- 對話框 ----------
    // tHerd.dialog({ title, url 或 template, size, onReady(內容), onSaved(結果) })
    // tHerd.dialog({ …, onApply(表單) })：不送後端，按下送出鈕只把內容交給頁面；回傳 false 就不關閉
    //   url       後端回傳的內容（partial）；template 是頁面上的 <template> 選擇器
    //   size      'lg'、'xl'，不給就是一般寬度
    // 內容用 .modal-body、.modal-footer 排版，有 <form> 時把兩者包在表單裡。
    // 表單送出走 tHerd.post：成功就關閉並呼叫 onSaved；失敗時視窗與已填的內容都留著，欄位錯誤標在欄位下方。
    // 改過內容還沒存就關閉時會先問一次
    var dialogCount = 0;
    tHerd.dialog = function (options) {
        if (options.template) {
            var content = document.querySelector(options.template).content.cloneNode(true);
            return Promise.resolve(openDialog(options, content));
        }
        return window.fetch(options.url).then(function (response) {
            if (response.status === 401) return null;
            if (!response.ok) {
                return showFailure(response, response.status === 404 ? '找不到這筆資料，可能已經被刪除，請重新整理' : '內容讀取失敗，請稍後再試')
                    .then(function () { return null; });
            }
            return response.text().then(function (html) {
                return openDialog(options, document.createRange().createContextualFragment(html));
            });
        }, function () {
            tHerd.error('無法連線到伺服器，請檢查網路後再試');
            return null;
        });
    };

    function openDialog(options, content) {
        var titleId = 'tHerdDialog' + (++dialogCount);
        var modal = document.createElement('div');
        modal.className = 'modal fade';
        modal.tabIndex = -1;
        modal.setAttribute('aria-labelledby', titleId);
        modal.innerHTML = '<div class="modal-dialog modal-dialog-centered modal-dialog-scrollable"><div class="modal-content">'
            + '<div class="modal-header"><h5 class="modal-title"></h5>'
            + '<button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="關閉"></button></div></div></div>';
        if (options.size) modal.firstChild.classList.add('modal-' + options.size);
        var title = modal.querySelector('.modal-title');
        title.id = titleId;
        title.textContent = options.title;
        modal.querySelector('.modal-content').appendChild(content);
        document.body.appendChild(modal);

        var form = modal.querySelector('form');
        var instance = new bootstrap.Modal(modal, form ? { backdrop: 'static' } : {});
        if (form) bindDialogForm(modal, form, instance, options);
        modal.addEventListener('shown.bs.modal', function () {
            var first = modal.querySelector('[autofocus], .modal-body :is(input:not([type="hidden"]), select, textarea):not(:disabled, [readonly])');
            if (first) first.focus();
        });
        modal.addEventListener('hidden.bs.modal', function () {
            instance.dispose();
            modal.remove();
        });

        tHerd.help(modal);
        if (options.onReady) options.onReady(modal);
        instance.show();
        return modal;
    }

    function bindDialogForm(modal, form, instance, options) {
        var dirty = false;
        form.addEventListener('input', function () { dirty = true; });
        form.addEventListener('change', function () { dirty = true; });
        if (window.jQuery && window.jQuery.validator && window.jQuery.validator.unobtrusive) {
            window.jQuery.validator.unobtrusive.parse(form);
        }

        modal.addEventListener('hide.bs.modal', function (e) {
            if (!dirty) return;
            e.preventDefault();
            tHerd.confirm({ text: '還有內容沒有儲存，確定要關閉嗎？', confirmText: '不儲存，關閉', danger: true }).then(function (ok) {
                if (!ok) return;
                dirty = false;
                instance.hide();
            });
        });

        form.addEventListener('submit', function (e) {
            e.preventDefault();
            var submitter = e.submitter;
            var skipCheck = submitter && submitter.formNoValidate;
            if (!skipCheck && window.jQuery && window.jQuery.validator && !window.jQuery(form).valid()) return;
            if (options.onApply) {
                if (options.onApply(form) === false) return;
                dirty = false;
                instance.hide();
                return;
            }
            // onSubmit(表單, 按下的鈕) 可以在送出前多問一次或改用別的方式送出；回傳 false 就不送
            Promise.resolve(options.onSubmit ? options.onSubmit(form, submitter) : true).then(function (go) {
                if (go === false) return;
                var data = new FormData(form);
                // 有好幾顆送出鈕時（例如核准、駁回），按下的那一顆也要一起送
                if (submitter && submitter.name) data.append(submitter.name, submitter.value);
                tHerd.post(submitter && submitter.hasAttribute('formaction') ? submitter.formAction : form.action, data, { button: submitter || form.querySelector('[type="submit"]'), form: form }).then(function (result) {
                    if (!result) return;
                    dirty = false;
                    instance.hide();
                    if (options.onSaved) options.onSaved(result);
                });
            });
        });
    }

    // 對話框裡再開對話框（例如編輯文章時選圖片）：Bootstrap 的層級全都一樣，誰在上面要看 HTML 的先後，
    // 這裡讓後開的一律在最上面；關掉後，下面那個還開著，頁面維持不能捲動
    document.addEventListener('show.bs.modal', function (e) {
        var opened = document.querySelectorAll('.modal.show').length;
        e.target.style.zIndex = opened ? 1055 + opened * 10 : '';
        // 遮罩在這個事件之後才加進頁面
        if (opened) Promise.resolve().then(function () {
            var backdrops = document.querySelectorAll('.modal-backdrop');
            if (backdrops.length > opened) backdrops[backdrops.length - 1].style.zIndex = 1050 + opened * 10;
        });
    });
    document.addEventListener('hidden.bs.modal', function () {
        if (!document.querySelector('.modal.show')) return;
        document.body.classList.add('modal-open');
        document.body.style.overflow = 'hidden';
    });

    function toFormData(data) {
        if (data instanceof FormData) return data;
        var form = new FormData();
        Object.keys(data || {}).forEach(function (name) {
            [].concat(data[name]).forEach(function (value) {
                if (value !== null && value !== undefined) form.append(name, value);
            });
        });
        return form;
    }

    // 下拉選到指定的值；既有資料不在選項裡時補一個，才不會悄悄變成第一個選項
    tHerd.selectValue = function (select, value) {
        var current = value === null || value === undefined ? '' : String(value);
        select.querySelectorAll('option[data-legacy]').forEach(function (option) { option.remove(); });
        select.value = current;
        if (current !== '' && select.value !== current) {
            var option = new Option(current + '（原本的值）', current);
            option.setAttribute('data-legacy', '');
            select.add(option);
            select.value = current;
        }
    };

    // jQuery.ajax 與自己用 XMLHttpRequest 的上傳元件
    var xhr = window.XMLHttpRequest && window.XMLHttpRequest.prototype;
    if (xhr) {
        var originalOpen = xhr.open;
        var originalSetHeader = xhr.setRequestHeader;
        var originalSend = xhr.send;
        xhr.open = function (method, url) {
            this.tHerdRequest = { method: method, url: url, hasToken: false };
            return originalOpen.apply(this, arguments);
        };
        xhr.setRequestHeader = function (name, value) {
            if (this.tHerdRequest && String(name).toLowerCase() === TOKEN_HEADER.toLowerCase()) {
                this.tHerdRequest.hasToken = true;
            }
            return originalSetHeader.apply(this, arguments);
        };
        xhr.send = function () {
            var req = this.tHerdRequest;
            if (req && isSameOrigin(req.url)) {
                this.addEventListener('load', function () {
                    if (this.status === 401) showSessionExpired();
                });
            }
            if (req && !req.hasToken && needsToken(req.method, req.url)) {
                originalSetHeader.call(this, TOKEN_HEADER, csrfToken);
            }
            return originalSend.apply(this, arguments);
        };
    }

    // ---------- DataTables 中文語系（全站一份，頁面不要再指定 language.url） ----------
    if (window.DataTable && window.DataTable.defaults && window.jQuery) {
        window.jQuery.extend(true, window.DataTable.defaults, {
            language: {
                processing: '<i class="fa-solid fa-dog fa-bounce fa-3x"></i>',
                lengthMenu: '顯示 _MENU_ 筆',
                search: '搜尋',
                info: '顯示第 _START_ 至 _END_ 筆，共 _TOTAL_ 筆',
                infoEmpty: '共 0 筆',
                infoFiltered: '（從 _MAX_ 筆中篩選）',
                emptyTable: '目前沒有資料',
                zeroRecords: '找不到符合的資料',
                loadingRecords: '載入中…',
                paginate: { first: '«', previous: '‹', next: '›', last: '»' },
                aria: { paginate: { first: '第一頁', previous: '上一頁', next: '下一頁', last: '最後一頁' } }
            }
        });
    }

    // ---------- 清單頁查詢列 ----------
    // 表格所在的卡片有 .list-toolbar 時，把 DataTables 的搜尋框放到查詢列最前面，
    // 筆數下拉放到表格左下角的筆數資訊前面，並套上和其他條件相同的樣式類別，
    // 全後台的位置與外觀才會一致（見 admin-common.css「清單頁版面」）。
    // 搬動的是原本的元素，DataTables 綁的事件和 id 都還在
    function findToolbar(node) {
        for (var el = node.parentElement; el; el = el.parentElement) {
            var bar = el.querySelector(':scope > .list-toolbar');
            if (bar) return bar;
            if (el.classList.contains('card')) return null;
        }
        return null;
    }

    function moveTableControls(table, api) {
        var container = table.closest('.dt-container, .dataTables_wrapper');
        if (!container) return;
        // 表格建好了，查詢列和表格可以顯示了（見 admin-common.css 的 .list-wait）
        var waiting = container.closest('.list-wait');
        if (waiting) waiting.classList.remove('list-wait');

        var toolbar = findToolbar(container);
        if (!toolbar) return;
        var search = container.querySelector('.dt-search, .dataTables_filter');
        var length = container.querySelector('.dt-length, .dataTables_length');
        var info = container.querySelector('.dt-info, .dataTables_info');
        if (search) {
            // 多條件的查詢區（.list-filter）是欄名在上的格子，其他頁是欄名接在左邊
            var fields = toolbar.querySelector('.list-fields');
            addClass(search, fields ? 'list-field' : 'input-group');
            if (!fields) addClass(search.querySelector('label'), 'input-group-text');
            addClass(search.querySelector('input'), 'form-control');
            (fields || toolbar).prepend(search);
        }
        if (length) {
            addClass(length.querySelector('select'), 'form-select');
            if (info) info.before(length);
        }
        addClearButton(toolbar, api);
    }

    function addClass(element, name) {
        if (element) element.classList.add(name);
    }

    // ---------- 清單頁「清除篩選」 ----------
    // 查詢列配著表格的頁面自動補上按鈕：欄位回到剛進頁面的值，表格回第一頁重新整理一次。
    // 在 <form> 裡的查詢列是整頁送出的，由頁面自己放「清除篩選」連結。
    // 欄位以外的狀態（分頁籤之類）由頁面監聽查詢列的 list:clear 事件還原
    function addClearButton(toolbar, api) {
        if (!api || toolbar.closest('form') || toolbar.querySelector('[data-list-clear]')) return;
        if (!toolbar.querySelector('input, select')) return;

        var button = document.createElement('button');
        button.type = 'button';
        button.className = 'btn btn-outline-secondary';
        button.setAttribute('data-list-clear', '');
        button.innerHTML = '<i class="fa-solid fa-xmark me-1"></i>清除篩選';
        button.addEventListener('click', function () {
            toolbar.querySelectorAll('input, select').forEach(resetField);
            toolbar.dispatchEvent(new CustomEvent('list:clear', { bubbles: true }));
            api.search('').draw();
        });

        // 多條件查詢區的按鈕固定在右下角那一欄，其他頁接在查詢列最後
        var target = toolbar;
        if (toolbar.classList.contains('list-filter')) {
            target = toolbar.querySelector(':scope > .list-buttons');
            if (!target) {
                target = toolbar.appendChild(document.createElement('div'));
                target.className = 'list-buttons';
            }
        }
        target.appendChild(button);
    }

    // 欄位回到 HTML 上寫的預設值；用腳本給預設值的欄位要一併設 defaultValue
    function resetField(field) {
        if (field.tagName === 'SELECT') {
            var index = Array.prototype.findIndex.call(field.options, function (option) { return option.defaultSelected; });
            field.selectedIndex = Math.max(index, 0);
        } else if (field.type === 'checkbox' || field.type === 'radio') {
            field.checked = field.defaultChecked;
        } else if (field.type !== 'hidden') {
            field.value = field.defaultValue;
        }
    }

    // ---------- 清單狀態記在網址上 ----------
    // 查詢條件、頁碼、筆數、排序都寫進網址：從編輯頁返回、重新整理、把網址傳給別人，看到的是同一份清單。
    //   var state = tHerd.listState('#dataTable', { keyword: '#keyword', brandId: '#brandFilter' });
    //   $('#dataTable').DataTable(Object.assign({ …設定… }, state));
    // 用 DataTables 內建搜尋框的頁面，關鍵字記在 q。
    // 到編輯頁的連結加 data-return，點下去時會帶上目前網址（returnUrl）
    tHerd.listState = function (tableSelector, fields) {
        var params = new URLSearchParams(location.search);
        var names = Object.keys(fields || {});
        names.forEach(function (name) {
            if (params.has(name)) document.querySelector(fields[name]).value = params.get(name);
        });

        window.jQuery(tableSelector).on('draw.dt', function () {
            var api = window.jQuery(this).DataTable();
            var info = api.page.info();
            // 網址上的頁碼已經沒有資料（例如那一頁的資料刪掉了）：改到最後一頁
            if (info.recordsDisplay > 0 && info.start >= info.recordsDisplay) return api.page('last').draw('page');

            var order = api.order()[0];
            var query = new URLSearchParams();
            if (api.search()) query.set('q', api.search());
            names.forEach(function (name) {
                var field = document.querySelector(fields[name]);
                var value = field.value.trim();
                if (value !== defaultValue(field)) query.set(name, value);
            });
            query.set('page', info.page + 1);
            query.set('size', info.length);
            if (order) query.set('sort', order[0] + '-' + order[1]);
            history.replaceState(null, '', '?' + query);
        });

        var options = {};
        var size = parseInt(params.get('size'), 10);
        var page = parseInt(params.get('page'), 10);
        var sort = /^(\d+)-(asc|desc)$/.exec(params.get('sort') || '');
        if (size > 0 && size <= 100) options.pageLength = size;
        if (page > 1) options.displayStart = (page - 1) * (options.pageLength || 10);
        if (sort) options.order = [[Number(sort[1]), sort[2]]];
        if (params.get('q')) options.search = { search: params.get('q') };
        return options;
    };

    function defaultValue(field) {
        if (field.tagName !== 'SELECT') return field.defaultValue;
        var selected = Array.prototype.find.call(field.options, function (option) { return option.defaultSelected; });
        return (selected || field.options[0] || { value: '' }).value;
    }

    // 伺服器分頁的清單。欄位的 name 就是送給後端的參數，條件跟著記在網址。
    // 下拉選單改了就查；文字與日期按 #btnSearch 或 Enter 才查，字打到一半不會被打斷。
    // 狀態分頁鈕（_ListTabs）也是一個欄位，按鈕上的筆數由後端回傳的 counts 更新。
    //   tHerd.queryTable('#表格', 網址, { keyword: '#keyword', tab: '#tab', … }, { order, columns })
    tHerd.queryTable = function (tableSelector, url, fields, options) {
        var names = Object.keys(fields);
        var table = window.jQuery(tableSelector).DataTable(Object.assign({
            serverSide: true,
            processing: true,
            searching: false,
            ajax: {
                url: url,
                data: function (d) { names.forEach(function (name) { d[name] = document.querySelector(fields[name]).value; }); }
            }
        }, options, tHerd.listState(tableSelector, fields)));

        var reload = function () { table.ajax.reload(); };
        var search = document.getElementById('btnSearch');
        if (search) search.addEventListener('click', reload);
        names.forEach(function (name) {
            var field = document.querySelector(fields[name]);
            var tabs = field.closest('.list-tabs');
            if (tabs) bindTabs(tabs, field, table);
            else if (field.tagName === 'SELECT') field.addEventListener('change', reload);
            else field.addEventListener('keydown', function (e) { if (tHerd.isEnter(e)) reload(); });
        });
        return table;
    };

    function bindTabs(tabs, field, table) {
        var buttons = tabs.querySelectorAll('[data-tab]');
        function select(value) {
            field.value = value;
            buttons.forEach(function (button) {
                var on = button.dataset.tab === value;
                button.classList.toggle('active', on);
                button.setAttribute('aria-pressed', on);
            });
        }
        select(field.value);
        buttons.forEach(function (button) {
            button.addEventListener('click', function () {
                select(button.dataset.tab);
                table.ajax.reload();
            });
        });
        // 清除篩選時回到剛進頁面的分頁，表格由清除按鈕重新整理
        document.addEventListener('list:clear', function () { select(field.defaultValue); });
        table.on('xhr.dt', function (e, settings, json) {
            var counts = (json && json.counts) || {};
            tabs.querySelectorAll('[data-count]').forEach(function (slot) {
                if (slot.dataset.count in counts) slot.textContent = counts[slot.dataset.count];
            });
        });
    }

    // ---------- 清單的儲存格與動作 ----------
    // 欄位的 render：tHerd.cell.text（空的顯示「－」）、tHerd.cell.date、tHerd.cell.dateTime、tHerd.cell.money、
    // tHerd.cell.tags(沒有時的文字)、tHerd.cell.buttons([...])、tHerd.cell.toggle(名稱欄位)、tHerd.cell.check(名稱欄位)。
    // 動作按鈕用 tHerd.rowActions('#表格', { 動作: function (row, 按鈕, table) {…} }) 接
    var TAGS_SHOWN = 3;
    var ROW_BUTTONS = {
        edit: { text: '編輯', icon: 'pen-to-square', kind: 'primary' },
        details: { text: '詳細', icon: 'circle-info', kind: 'secondary' },
        remove: { text: '刪除', icon: 'trash-can', kind: 'danger' }
    };

    document.addEventListener('click', function (e) {
        var button = e.target.closest && e.target.closest('[data-tag-more]');
        if (!button) return;
        var open = button.getAttribute('aria-expanded') !== 'true';
        var count = button.getAttribute('data-tag-more');
        button.parentElement.querySelectorAll('.tag-chip:nth-child(n+' + (TAGS_SHOWN + 1) + ')').forEach(function (chip) {
            chip.classList.toggle('d-none', !open);
        });
        button.setAttribute('aria-expanded', open);
        button.setAttribute('aria-label', open ? '收合' : '再顯示 ' + count + ' 個');
        button.textContent = open ? '收合' : '+' + count;
    });

    tHerd.cell = {
        text: function (value, type) {
            if (type !== 'display') return value;
            return value === null || value === undefined || value === '' ? '－' : tHerd.escapeHtml(value);
        },
        // 後端的時間就是台灣時間，照字面顯示，不經過瀏覽器的時區換算
        date: function (value, type) {
            return type === 'display' && value ? value.slice(0, 10).replace(/-/g, '/') : tHerd.cell.text(value, type);
        },
        dateTime: function (value, type) {
            return type === 'display' && value ? value.slice(0, 16).replace('T', ' ').replace(/-/g, '/') : tHerd.cell.text(value, type);
        },
        money: function (value, type) {
            return type === 'display' && value !== null && value !== undefined ? tHerd.money(value) : tHerd.cell.text(value, type);
        },
        // 每顆按鈕寫 'edit' 這種現成的，或 { action, text, icon, kind }
        buttons: function (buttons) {
            var html = '<div class="table-actions">' + buttons.map(function (item) {
                var b = typeof item === 'string' ? Object.assign({ action: item }, ROW_BUTTONS[item]) : item;
                return '<button type="button" class="btn btn-sm btn-outline-' + (b.kind || 'secondary') + '" data-action="' + b.action + '">'
                    + '<i class="fa-solid fa-' + b.icon + ' me-1"></i>' + b.text + '</button>';
            }).join('') + '</div>';
            return function (value, type) { return type === 'display' ? html : ''; };
        },
        // 一格裡有好幾個短詞（標籤、關鍵字）：先顯示幾個，其餘按「+N」展開；沒有時顯示 empty
        tags: function (empty) {
            return function (items, type) {
                if (type !== 'display') return items.join(' ');
                if (!items.length) return '<span class="text-muted">' + tHerd.escapeHtml(empty) + '</span>';
                // 只多一個時直接顯示，收起來省不到空間
                var shown = items.length > TAGS_SHOWN + 1 ? TAGS_SHOWN : items.length;
                var html = items.map(function (item, i) {
                    var text = tHerd.escapeHtml(item);
                    return '<span class="tag-chip' + (i < shown ? '' : ' d-none') + '" title="' + text + '">' + text + '</span>';
                }).join('');
                var hidden = items.length - shown;
                return '<div class="tag-list">' + html
                    + (hidden ? '<button type="button" class="tag-more" aria-expanded="false" data-tag-more="' + hidden + '" aria-label="再顯示 ' + hidden + ' 個">+' + hidden + '</button>' : '')
                    + '</div>';
            };
        },
        check: function (nameField) {
            return function (value, type, row) {
                return type === 'display' ? '<input type="checkbox" class="form-check-input" data-check aria-label="勾選 ' + tHerd.escapeHtml(row[nameField]) + '">' : '';
            };
        },
        // 一列有兩個以上的開關時，第二個起給 action（rowActions 的名稱）與 label（開關代表什麼）
        toggle: function (nameField, action, label) {
            return function (on, type, row) {
                if (type !== 'display') return on;
                return '<div class="form-check form-switch table-switch"><input type="checkbox" role="switch" class="form-check-input"'
                    + ' data-action="' + (action || 'toggle') + '" aria-label="' + (label || '啟用') + ' ' + tHerd.escapeHtml(row[nameField]) + '"'
                    + (on ? ' checked' : '') + '></div>';
            };
        }
    };

    // 清單勾選：表格加 class="grid-select"，勾選欄放第一欄用 tHerd.cell.check，表頭放 <input type="checkbox" data-check-all>。
    // var picked = tHerd.rowSelect('#表格')；picked() 回傳這一頁勾選的列資料
    tHerd.rowSelect = function (tableSelector) {
        var element = document.querySelector(tableSelector);
        var table = window.jQuery(element).DataTable();
        var checkAll = element.querySelector('[data-check-all]');
        var boxes = function () { return Array.from(element.querySelectorAll('[data-check]')); };

        function show() {
            var all = boxes();
            var count = all.filter(function (box) { return box.checked; }).length;
            all.forEach(function (box) { box.closest('tr').classList.toggle('is-selected', box.checked); });
            checkAll.checked = count > 0 && count === all.length;
            checkAll.indeterminate = count > 0 && count < all.length;
        }
        checkAll.addEventListener('change', function () {
            boxes().forEach(function (box) { box.checked = checkAll.checked; });
            show();
        });
        element.addEventListener('change', function (e) { if (e.target.matches('[data-check]')) show(); });
        table.on('draw', show);

        return function () {
            return boxes().filter(function (box) { return box.checked; })
                .map(function (box) { return table.row(box.closest('tr')).data(); });
        };
    };

    tHerd.rowActions = function (tableSelector, handlers) {
        var element = document.querySelector(tableSelector);
        ['click', 'change'].forEach(function (type) {
            element.addEventListener(type, function (e) {
                var control = e.target.closest('[data-action]');
                if (!control || (control.type === 'checkbox') !== (type === 'change')) return;
                var table = window.jQuery(element).DataTable();
                var handler = handlers[control.dataset.action];
                if (handler) handler(table.row(control.closest('tr')).data(), control, table);
            });
        });
    };

    // 清單上的啟用開關：先問再改，取消或失敗時開關回到原樣。
    // tHerd.toggleActive(開關, { url, data, confirm: function (on) { return 確認訊息 }, done })
    tHerd.toggleActive = function (input, options) {
        var on = input.checked;
        input.checked = !on;
        var message = options.confirm && options.confirm(on);
        var asked = message ? tHerd.confirm({ text: message, confirmText: on ? '啟用' : '停用', danger: !on }) : Promise.resolve(true);
        return asked.then(function (ok) {
            if (!ok) return;
            return tHerd.post(options.url, Object.assign({ isActive: on }, options.data), { button: input }).then(function (result) {
                if (!result) return;
                input.checked = on;
                tHerd.done(result.message || (on ? '已啟用' : '已停用'));
                if (options.done) options.done();
            });
        });
    };

    ['pointerdown', 'click'].forEach(function (type) {
        document.addEventListener(type, function (e) {
            var link = e.target.closest && e.target.closest('a[data-return]');
            if (!link) return;
            var url = new URL(link.href, location.href);
            url.searchParams.set('returnUrl', location.pathname + location.search);
            link.href = url.pathname + url.search;
        }, true);
    });

    // ---------- 表單 ----------
    // 必填、範圍等檢查沒過的欄位在收合區塊裡時先展開，不然使用者看不到是哪一欄
    document.addEventListener('invalid', function (e) {
        for (var panel = e.target.closest('.collapse:not(.show)'); panel; panel = panel.parentElement.closest('.collapse:not(.show)')) {
            panel.classList.add('show');
            document.querySelectorAll('[data-bs-target="#' + panel.id + '"], [aria-controls="' + panel.id + '"]').forEach(function (toggle) {
                toggle.classList.remove('collapsed');
                toggle.setAttribute('aria-expanded', 'true');
            });
        }
    }, true);

    // 整頁送出的寫入表單：連按兩下只送一次。幾秒後恢復，下載檔案這類送出後還留在原頁的表單才能再用
    window.addEventListener('submit', function (e) {
        var form = e.target;
        if (e.defaultPrevented || form.method !== 'post') return;
        if (form.dataset.submitting) {
            e.preventDefault();
            return;
        }
        form.dataset.submitting = '1';
        setTimeout(function () { delete form.dataset.submitting; }, 3000);
    });

    // 整頁的編輯表單加 data-warn-unsaved：改過還沒存就離開時，瀏覽器會先問一次。
    // 用背景請求存檔的頁面，存好後對表單發 form:saved 事件
    document.querySelectorAll('form[data-warn-unsaved]').forEach(function (form) {
        var dirty = false;
        ['input', 'change'].forEach(function (type) {
            form.addEventListener(type, function () { dirty = true; });
        });
        form.addEventListener('form:saved', function () { dirty = false; });
        window.addEventListener('submit', function (e) {
            if (e.target === form && !e.defaultPrevented) dirty = false;
        });
        window.addEventListener('beforeunload', function (e) {
            if (dirty) e.preventDefault();
        });
    });

    // 沒有另外寫訊息的欄位，預設訊息改成中文
    if (window.jQuery && window.jQuery.validator) {
        var format = window.jQuery.validator.format;
        window.jQuery.extend(window.jQuery.validator.messages, {
            required: '這一欄必填',
            email: '請輸入正確的 Email',
            url: '請輸入正確的網址',
            date: '請輸入正確的日期',
            number: '請輸入數字',
            digits: '請輸入整數',
            equalTo: '兩次輸入的內容不同',
            maxlength: format('最多 {0} 字'),
            minlength: format('至少 {0} 字'),
            rangelength: format('字數需介於 {0} 到 {1}'),
            range: format('需介於 {0} 到 {1}'),
            max: format('不可大於 {0}'),
            min: format('不可小於 {0}'),
            step: format('需為 {0} 的倍數')
        });
    }

    // ---------- DataTables 共用設定 ----------
    // 1. 欄寬交給瀏覽器依內容計算：自動計算的欄寬會被當成最小寬度，
    //    讓 cell-truncate 長文字欄無法縮短、整張表被撐寬。
    // 2. 表格加了 dt-loading 的，初始化完成才顯示（見 admin-common.css）。
    // 有些頁面會自己再載入一次 DataTables（版本也不一定相同），所以不改全域預設值，
    // 而是聽每張表初始化的事件（事件會冒泡到 document）。
    var hooked = [];

    function hookDataTables($) {
        if (!$ || !$.fn || hooked.indexOf($) !== -1) return;
        hooked.push($);

        // preInit 時搜尋框、筆數下拉已經建好但還沒畫到畫面上，這時就搬；
        // 等到 init 才搬的話，伺服器分頁的表格要等資料回來，會先看到原本的排法再跳一次
        $(document).on('preInit.dt', function (e, settings) {
            if (settings && settings.oFeatures) {
                settings.oFeatures.bAutoWidth = false;
            }
            moveTableControls(e.target, tableApi(settings));
        });

        // 清單讀取失敗：DataTables 預設跳出英文警告視窗。登入逾時由上面的 401 處理，不重複跳
        if ($.fn.dataTable && $.fn.dataTable.ext) {
            $.fn.dataTable.ext.errMode = function (settings, helpPage, message) {
                console.error(message);
                if (!(settings.jqXHR && settings.jqXHR.status === 401)) tHerd.error('清單讀取失敗，請重新整理頁面再試');
            };
        }

        $(document).on('init.dt', function (e, settings) {
            if (e.target && e.target.classList) {
                e.target.classList.remove('dt-loading');
                moveTableControls(e.target, tableApi(settings));
            }
        });

        function tableApi(settings) {
            return settings && $.fn.dataTable ? new $.fn.dataTable.Api(settings) : null;
        }
    }

    hookDataTables(window.jQuery);

    // 有些頁面會在自己的 Scripts 區塊再載入一份 jQuery（window.jQuery 被換成新的一份），
    // 之後的 DataTables 事件只會在新的那份觸發，所以換的時候也要掛上上面的設定。
    var currentJQuery = window.jQuery;
    try {
        Object.defineProperty(window, 'jQuery', {
            configurable: true,
            get: function () { return currentJQuery; },
            set: function (value) {
                currentJQuery = value;
                hookDataTables(value);
            }
        });
    } catch (err) {
        // 無法攔截時維持原狀（只影響重複載入 jQuery 的頁面）
    }

    // 保險：DataTables 沒有成功初始化（例如 CDN 載入失敗）時，不要讓表格一直隱藏
    window.addEventListener('load', function () {
        setTimeout(function () {
            document.querySelectorAll('table.dt-loading').forEach(function (table) {
                table.classList.remove('dt-loading');
            });
        }, 3000);
    });

    // ---------- 長文字儲存格 ----------
    // 被「…」省略的儲存格，滑鼠移上去時顯示完整內容。
    // 每次都重算，內容改過（例如行內編輯）提示也會跟著更新；頁面自己設的 title 不動。
    document.addEventListener('mouseover', function (e) {
        var cell = e.target.closest && e.target.closest('td.cell-truncate');
        if (!cell) return;
        if (cell.hasAttribute('title') && !cell.hasAttribute('data-auto-title')) return;
        if (cell.scrollWidth > cell.clientWidth) {
            cell.setAttribute('title', cell.textContent.trim());
            cell.setAttribute('data-auto-title', '');
        } else if (cell.hasAttribute('data-auto-title')) {
            cell.removeAttribute('title');
            cell.removeAttribute('data-auto-title');
        }
    });

    // ---------- 欄位說明 ----------
    // 標籤或表頭加 data-help="說明文字"，後面自動補一個問號按鈕：點一下顯示，點別處或按 Esc 收起；空字串不補。
    // 按鈕放在標籤裡面不會誤觸欄位（點按鈕不會觸發 label）
    function addHelpButton(holder) {
        var button = document.createElement('button');
        button.type = 'button';
        button.className = 'help-tip';
        button.setAttribute('aria-label', holder.textContent.trim() + '的說明');
        button.innerHTML = '<i class="fa-solid fa-circle-question" aria-hidden="true"></i>';
        holder.appendChild(button);

        new bootstrap.Popover(button, {
            content: holder.getAttribute('data-help'),
            trigger: 'focus',
            placement: 'top',
            container: 'body'
        });
        // 有些瀏覽器點按鈕不會讓它取得焦點，這裡補上
        // 放在 DataTables 表頭時，點按鈕或按 Enter／空白鍵不能連帶觸發欄位排序
        var inHeader = holder.tagName === 'TH';
        button.addEventListener('click', function (e) {
            if (inHeader) e.stopPropagation();
            button.focus();
        });
        button.addEventListener('keydown', function (e) {
            if (inHeader) e.stopPropagation();
            if (e.key === 'Escape') button.blur();
        });
    }

    // 之後才加進畫面的內容（例如從 <template> 複製的），加進去時呼叫一次 tHerd.help(那一塊)
    tHerd.help = function (scope) {
        if (window.bootstrap && bootstrap.Popover) scope.querySelectorAll('[data-help]:not([data-help=""])').forEach(addHelpButton);
    };
    tHerd.help(document);
})();
