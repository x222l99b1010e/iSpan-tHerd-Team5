// 1 待處理、2 已回覆、3 已結案；0 是舊資料，也是待處理
const BADGES = { 0: 'text-bg-warning', 1: 'text-bg-warning', 2: 'text-bg-success', 3: 'text-bg-secondary' }

/** 客服紀錄狀態的標籤樣式 */
export const ticketBadge = (statusCode) => BADGES[statusCode] ?? 'text-bg-light'
