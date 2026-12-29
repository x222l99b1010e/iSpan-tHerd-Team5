/** 欄位有錯時加在輸入框的屬性：外框變紅，報讀軟體也會念出錯誤。錯誤文字的 id 要是「欄位 id-error」 */
export const errorAttrs = (id, message) => (message ? { class: 'is-invalid', 'aria-invalid': true, 'aria-describedby': `${id}-error` } : {})
