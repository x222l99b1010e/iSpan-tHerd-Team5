/** 前台 API 的網址，給不經過 /api 轉送的客服聊天與 Google 登入用。打包正式版時要設定 VITE_API_ORIGIN */
export const API_ORIGIN = (import.meta.env.VITE_API_ORIGIN || 'https://localhost:7103').replace(/\/+$/, '')
