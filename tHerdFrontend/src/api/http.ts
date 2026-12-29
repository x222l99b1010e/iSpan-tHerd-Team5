import axios, { type AxiosError } from 'axios'
import { useAuthStore } from '@/stores/auth'

declare module 'axios' {
  interface AxiosRequestConfig {
    /** 401 時不要續期再重試（續期本身、已經重試過的） */
    skipRefresh?: boolean
    /** 用 POST 送條件的查詢，和 GET 一樣沒登入也能重送 */
    isQuery?: boolean
  }
}

/** 全站呼叫後端都用這一個：自動帶登入憑證，過期時續期再重試一次。上傳檔案請把 timeout 設長一點 */
export const http = axios.create({ baseURL: '/api', timeout: 15_000 })

/** 上傳檔案的時間上限 */
export const UPLOAD_TIMEOUT = 60_000

http.interceptors.request.use((config) => {
  const { accessToken } = useAuthStore()
  if (accessToken) config.headers.Authorization = `Bearer ${accessToken}`
  return config
})

http.interceptors.response.use(undefined, async (error: AxiosError) => {
  const request = error.config
  if (error.response?.status !== 401 || !request || request.skipRefresh || !request.headers.Authorization) throw error

  const auth = useAuthStore()
  // 等待期間別的請求可能已經換好新的憑證，直接重試就好
  const hasNewToken = auth.isAuthenticated && request.headers.Authorization !== `Bearer ${auth.accessToken}`
  if (!hasNewToken && !(await auth.refresh())) {
    // 登入已經結束：查資料的改用訪客身分重讀；會存資料的不重送，免得會員送出的東西算成訪客的
    const isQuery = request.isQuery || request.method === 'get'
    if (auth.isAuthenticated || !isQuery) throw error
    request.headers.delete('Authorization')
  }
  return http.request({ ...request, skipRefresh: true })
})

/** 後端說明原因的錯誤直接用它的訊息；連不上、逾時或系統錯誤（5xx）用 fallback，說得比較清楚是哪件事沒完成 */
export function errorText(error: any, fallback = '操作失敗，請稍後再試'): string {
  const response = error?.response
  return (response?.status < 500 && response.data?.message) || fallback
}

export default http
