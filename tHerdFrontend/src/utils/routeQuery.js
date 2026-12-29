/** 後端收的最大頁碼 */
const MAX_PAGE = 10_000

/** 網址上的頁碼，亂打的當成第一頁 */
export const pageOf = (query) => Math.min(MAX_PAGE, Math.max(1, Number.parseInt(query.page, 10) || 1))
