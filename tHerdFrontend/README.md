# tHerd 前台

Vue 3 + Vite。整個專案的說明、後端怎麼啟動、設定要填什麼，見[上一層的 README](../README.md)。

## 指令

| 指令 | 作用 |
|---|---|
| `npm install` | 安裝套件 |
| `npm run dev` | 本機開發，<http://localhost:5173> |
| `npm run build` | 打包到 `dist` |
| `npm run preview` | 看打包後的結果 |
| `npm run lint` | 檢查並自動修正程式寫法 |
| `npm run ngrok:backend` | 把本機的前台 API 開放到外面，測試綠界付款通知時用（要先安裝 ngrok） |

## 設定

開發用的設定寫在 `.env.development.local`（不進版控），格式見 `.env.example`。

| 變數 | 用途 |
|---|---|
| `VITE_API_ORIGIN` | 前台 API 的網址，Google 登入與聊天室會直接連過去。預設 `https://localhost:7103`，打包正式版時一定要設 |
| `VITE_PROXY_TARGET` | 開發時 `/api` 轉送到哪裡，預設 `https://localhost:7103`。這個要設成系統的環境變數，寫在 `.env` 沒有作用 |
| `VITE_DEV_AUTO_LOGIN`、`VITE_DEV_ACCOUNTS`、`VITE_DEV_REGISTRATION` | 只在本機開發有效的測試帳號 |

正式環境的 `/api` 要由放前台網頁的網站轉送到前台 API。

## 資料夾

| 資料夾 | 內容 |
|---|---|
| `src/api` | 呼叫後端的函式，都經過 `http.ts`：登入憑證、逾時、錯誤訊息在那裡處理 |
| `src/pages` | 各頁面，依模組分資料夾 |
| `src/components` | 元件；`ui`、`common` 是共用的 |
| `src/composables` | 可以重複使用的邏輯，例如分頁清單、彈出視窗 |
| `src/stores` | 登入狀態等跨頁面的資料 |
| `src/utils` | 日期、金額、檔案下載等工具 |
| `src/router` | 路由，一個模組一個檔案 |
