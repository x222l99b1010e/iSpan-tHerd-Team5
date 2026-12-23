const BADGES = { 待處理: 'text-bg-warning', 已回覆: 'text-bg-success', 已結案: 'text-bg-secondary' }

/** 客服紀錄狀態的標籤樣式 */
export const ticketBadge = (status) => BADGES[status] ?? 'text-bg-light'
