// 可以打字搜尋的下拉與多選（Select2）：
//   tHerd.searchSelect(select, { placeholder, allowClear, tags })
//     tags  多選時可以直接打字新增，用逗號或頓號分隔
// 一般的 <select>，表單照原本的方式取值；選取後會發出 change 事件
(function () {
    'use strict';

    const LANGUAGE = {
        noResults: () => '找不到符合的項目',
        searching: () => '搜尋中…',
        removeAllItems: () => '全部移除',
        removeItem: () => '移除'
    };

    tHerd.searchSelect = function (select, options) {
        const settings = Object.assign({ width: '100%', language: LANGUAGE }, options);
        if (settings.tags) settings.tokenSeparators = [',', '，', '、'];
        // 對話框會把焦點留在自己裡面，選單要放進對話框才打得了字
        const modal = select.closest('.modal');
        if (modal) settings.dropdownParent = window.jQuery(modal);

        const picker = window.jQuery(select).select2(settings);
        // Select2 只通知 jQuery，補一個瀏覽器的事件，「還沒存檔」這類檢查才收得到
        picker.on('select2:select select2:unselect select2:clear', () => select.dispatchEvent(new Event('change', { bubbles: true })));
        if (modal) modal.addEventListener('hide.bs.modal', () => picker.select2('close'));
        return picker;
    };
})();
