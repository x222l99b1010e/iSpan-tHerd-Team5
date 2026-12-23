import { fileURLToPath, URL } from 'node:url'

import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

// 開發時 /api 轉發到哪個後端；沒設定就用本機 SharedApi 的 https 埠
const apiProxyTarget = process.env.VITE_PROXY_TARGET || 'https://localhost:7103'

// https://vite.dev/config/
export default defineConfig(({ command }) => ({
  // 正式版拿掉除錯用的輸出，免得訪客的主控台看得到會員與訂單資料；錯誤與警告保留
  esbuild: command === 'build' ? { pure: ['console.log', 'console.info', 'console.debug', 'console.table'] } : undefined,
  plugins: [
    vue(),
  ],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url))
    },
  },
  server: {
    proxy: {
      // 你前端呼叫 /api/* → 轉發到 SharedApi
      '/api': {
        target: apiProxyTarget, // 預設 https://localhost:7103，可用環境變數 VITE_PROXY_TARGET 改
        changeOrigin: true,
        secure: false, // 本機自簽憑證用 false；若後端是 http 就可移除
      },
    },
  }
}))
