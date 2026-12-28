# tHerd 全方位健康電商

> 僅供個人學術練習使用，無任何商業行為。

tHerd 是一個以「健康資訊 × 營養分析 × 電商導購」為核心的全端專案，模擬 iHerb 式的保健食品平台。
整體採前後端分離架構（Vue 3 + ASP.NET Core + SQL Server），包含購物流程、後台管理、CMS 內容管理、營養資料分析與多食材比較。

## 我負責的部分

### 內容模組

後台以 ASP.NET Core MVC + Razor Class Library 建置 CMS：

- 健康文章管理：草稿、已發佈、排程發佈
- 區塊化的內容編輯：圖文、圖片、導購按鈕（CTA）
- 標籤與分類，標籤可以連到商品
- 背景服務依時間自動發佈與下架文章

前台以 Vue 3 呈現文章：

- 目錄錨點跳轉、固定在側邊的目錄、自動標示目前段落
- 付費文章：試讀、LINE Pay 付款、我買過的文章
- 相關推薦文章與標籤商品

### 營養分析模組

使用約 23 萬筆營養成分資料（2,181 種食材、107 種營養素）：

- 食材搜尋與排序（名稱、類別、常用營養素）
- 2～8 種食材的比較，可切換常用營養素或自選，最多 16 種營養素
- 圖表呈現：長條圖、雷達圖、熱圖、百分比堆疊圖、箱型圖
- 匯出 CSV 與圖片
- 查詢只讀需要的食材與營養素，不把整份資料載入記憶體

## 專案價值

使用者可以「先看懂健康觀念 → 用數據比較 → 連到商品頁購買」，建立導購連動效果。

## 技術架構

| 部分 | 使用 |
|---|---|
| 前台 | Vue 3、Vite、Vue Router、Pinia、Bootstrap 5、ECharts、SignalR |
| 前台 API | ASP.NET Core 10 Web API、JWT、SignalR |
| 後台 | ASP.NET Core 10 MVC、Razor Class Library（一個模組一個）、Cookie 登入 |
| 資料 | SQL Server、EF Core、Dapper |
| 外部服務 | 綠界（信用卡、超商電子地圖）、LINE Pay、Cloudinary、Google 登入、reCAPTCHA、SMTP |

## 專案結構

| 資料夾 | 內容 |
|---|---|
| `tHerdFrontend` | 前台網頁，說明見 [tHerdFrontend/README.md](tHerdFrontend/README.md) |
| `tHerdBackend.SharedApi` | 前台 API 與即時客服的聊天室 |
| `tHerdBackend.Admin` | 後台網站 |
| `tHerdBackend.Module` | 後台各模組的頁面：商品 PROD、品牌與庫存 SUP、訂單 ORD、行銷 MKT、內容 CNT、客服 CS、會員 USER、系統 SYS |
| `tHerdBackend.StyleMain` | 後台共用的版面、樣式與元件 |
| `tHerdBackend.Share` | 前台 API 與後台共用：`Core`（資料格式、介面、工具）、`Infra`（資料庫）、`Services`（商業邏輯）、`Composition`（服務登記） |
| `tHerdBackend.Tests` | 自動化測試：訂單狀態、庫存、優惠券、權限 |

## 在本機執行

需要：

- .NET SDK 10 以上，以及 ASP.NET Core 10 執行環境
- Node.js 20.19 以上，或 22.12 以上
- SQL Server 或 LocalDB，還原專案的資料庫備份（備份不在這裡，請向組員索取）

步驟：

1. 填設定。`tHerdBackend.SharedApi` 與 `tHerdBackend.Admin` 各有一份 `secrets.example.json`，複製到專案資料夾以外的地方填好，再在各自的資料夾匯入：

   ```powershell
   Get-Content 填好的檔案.json | dotnet user-secrets set
   ```

2. 啟動前台 API（<https://localhost:7103>，開發時有 `/swagger`）：

   ```powershell
   dotnet run --project tHerdBackend.SharedApi --launch-profile https
   ```

3. 啟動後台（<https://localhost:7157>）：

   ```powershell
   dotnet run --project tHerdBackend.Admin --launch-profile https
   ```

4. 啟動前台（<http://localhost:5173>）：

   ```powershell
   cd tHerdFrontend
   npm install
   npm run dev
   ```

## 執行測試

```powershell
dotnet test tHerdBackend.Tests
```

- 需要 LocalDB。測試會在上面建立 `therd_test` 資料庫，跑完就刪掉，不會用到開發的資料庫。要換別的 SQL Server，把不含資料庫名稱的連線字串放在環境變數 `THERD_TEST_SQL`。
- 網站正在執行時，程式檔被佔用會建置失敗；先停掉網站，或加上 `-c Release`。
- 推送到 GitHub 後會自動建置、執行測試與前端語法檢查，設定在 `.github/workflows/check.yml`。

## 設定

金鑰與密碼只放在 user-secrets（本機）或環境變數（部署），不要寫進會進版控的檔案。環境變數用兩個底線代替冒號，例如 `Jwt__SigningKey`。

前台 API 啟動時會檢查：標「必填」的沒填就不啟動；標「正式必填」的，本機開發只提醒，其他環境不啟動。

### 前台 API（tHerdBackend.SharedApi）

| 設定 | 必填 | 用途 |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | 必填 | 資料庫連線 |
| `Jwt:Issuer`、`Jwt:Audience`、`Jwt:SigningKey` | 必填 | 登入憑證，後台要填一樣的 |
| `Authentication:Google:ClientId`、`ClientSecret` | 必填 | Google 登入，導回網址是 `/signin-google` |
| `CloudinarySettings:CloudName`、`ApiKey`、`ApiSecret` | 必填 | 圖片上傳 |
| `Auth:FrontBaseUrl` | 正式必填 | 前台網址，信件連結與付款後轉址用。本機預設 `http://localhost:5173` |
| `Cors:AllowedOrigins` | 正式必填 | 可以呼叫的網站（陣列），要包含前台與後台 |
| `Recaptcha:Secret` | 正式必填 | 登入頁的「我不是機器人」 |
| `SmtpSettings:smtpMailAddress`、`smtpMailPassword` | 正式必填 | 寄信帳號；`smtpHost`、`smtpPort` 預設 Gmail |
| `ECPay:Payment:MerchantID`、`HashKey`、`HashIV`、`PaymentUrl` | 正式必填 | 綠界信用卡付款 |
| `ECPay:Payment:OrderResultUrl` | 正式必填 | 綠界通知付款結果的網址：`{前台 API}/api/ord/payment/ecpay/notify`，要能從外面連到 |
| `ECPay:Payment:ReturnUrl` | 正式必填 | 客人付款後按「返回商店」要去的頁面：`{前台}/order/complete` |
| `LinePay:ChannelId`、`ChannelSecret`、`BaseUrl` | 正式必填 | 付費文章的付款 |
| `LinePay:ConfirmUrl`、`CancelUrl` | 正式必填 | `{前台 API}/api/cnt/payments/linepay/confirm` 與 `/cancel` |
| `ECPay:Logistics:MerchantID`、`MapUrl`、`ServerReplyUrl` | | 超商電子地圖，前台還沒有開放超商取貨 |
| `Orders:CheckoutLogisticsIds` | | 結帳可以選的物流商編號，逗號分隔 |
| `Orders:UnpaidCancelDays` | | 幾天沒付款自動取消訂單，預設 3，0 是不取消。取消前會向綠界確認沒有付款，由前台 API 執行 |
| `CustomerChat:KeepDays` | | 即時客服對話保留天數，預設 180。前台即時客服頁與後台客服頁的說明都寫 180 天，改了要一起改 |
| `DataProtection:KeyPath` | | 信件連結與訪客客服對話的加密金鑰位置，預設在執行帳號的 LocalAppData |
| `ReverseProxy:KnownProxies` | | 前面有反向代理時，填代理的 IP（陣列）；沒填的話所有人會共用同一個次數限制 |
| `DevAuth:Enabled`、`DevAuth:Email` | | 只在本機開發有效：開網頁自動登入測試帳號 |

### 後台（tHerdBackend.Admin）

| 設定 | 必填 | 用途 |
|---|---|---|
| `ConnectionStrings:DefaultConnection`、`ConnectionStrings:THerdDB` | 必填 | 帳號與業務資料的連線，目前是同一個資料庫 |
| `CloudinarySettings:CloudName`、`ApiKey`、`ApiSecret` | 必填 | 圖片庫 |
| `Jwt:Issuer`、`Jwt:Audience`、`Jwt:SigningKey` | 必填 | 即時客服連到前台 API 用，要和前台 API 一樣 |
| `CustomerChat:HubUrl` | 必填 | 聊天室網址：`{前台 API}/chatHub` |
| `Auth:AdminPublicBaseUrl` | | 後台對外網址；沒填的話，正式環境不提供忘記密碼 |
| `SmtpSettings` | | 同前台 API |
| `Orders:UnpaidCancelDays` | | 訂單頁說明寫的付款期限，要和前台 API 一樣 |
| `DataProtection:KeyPath` | | 登入 cookie 加密金鑰的位置，預設在執行帳號的 LocalAppData |
| `SuperAdminAccount`、`SuperAdminPassword` | | 資料庫裡沒有啟用中的超級管理員時，用這組建立 |

## 部署時注意

- 前台 API 與後台要一起更新，兩邊共用登入憑證與聊天室的格式。
- 即時客服的連線狀態、次數限制存在記憶體，前台 API 目前只能開一台。
- 前台 API 的回應已經有安全標頭；放前台網頁的網站也要自己設定 `X-Content-Type-Options: nosniff`、`Referrer-Policy: strict-origin-when-cross-origin`，以及 `Content-Security-Policy: frame-ancestors 'none'`，並把找不到的路徑導到 `index.html`。
