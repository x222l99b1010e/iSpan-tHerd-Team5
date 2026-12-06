// 後台共用腳本（由 _AdminLayout 載入）
(function () {
    'use strict';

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

        $(document).on('preInit.dt', function (e, settings) {
            if (settings && settings.oFeatures) {
                settings.oFeatures.bAutoWidth = false;
            }
        });

        $(document).on('init.dt', function (e) {
            if (e.target && e.target.classList) {
                e.target.classList.remove('dt-loading');
            }
        });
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
})();
