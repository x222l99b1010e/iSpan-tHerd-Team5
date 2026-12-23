// 後端（SharedApi）網站根網址，給「不走 /api 代理」的地方用：
// 圖片與檔案路徑（/uploads、/file?id=）、SignalR 聊天室、Google 登入轉址。
// 部署時在 .env.production 設 VITE_API_ORIGIN；沒設就用本機 https 埠。
export const API_ORIGIN = (import.meta.env.VITE_API_ORIGIN || 'https://localhost:7103').replace(/\/+$/, '')
