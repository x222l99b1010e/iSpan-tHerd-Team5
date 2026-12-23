import axios, { type AxiosError } from 'axios'
import { useAuthStore } from '@/stores/auth'

declare module 'axios' {
  interface AxiosRequestConfig {
    /** 401 時不要續期再重試（續期本身、已經重試過的） */
    skipRefresh?: boolean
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
  if (!hasNewToken && !(await auth.refresh())) throw error
  return http.request({ ...request, skipRefresh: true })
})

/** 後端說明原因的錯誤直接用它的訊息；連不上、逾時或系統錯誤用 fallback */
export function errorText(error: any, fallback = '操作失敗，請稍後再試'): string {
  const data = error?.response?.data
  return data?.message || data?.error || fallback
}

export default http
