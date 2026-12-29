import { defineStore } from 'pinia'
import { http } from '@/api/http'
import { clearRecentlyViewed } from '@/utils/recentlyViewed'

export interface Member {
  id: string
  email: string
  name: string
  userNumberId: number
  roles: string[]
}

/** 後端登入類端點的回應：成功時有 accessToken，還差一步時是另外兩個欄位之一 */
export interface SignInResult {
  accessToken?: string
  expiresAt?: string
  user?: Member
  twoFactorTicket?: string
  needsEmailConfirm?: boolean
}

type EndReason = 'logout' | 'expired' | 'other-tab'

// 登入憑證只放在記憶體，續期憑證在 HttpOnly cookie，被注入的腳本都拿不走。
// 瀏覽器只記「有登入過、是哪個會員」，用來決定開網頁時要不要續期，也讓其他分頁知道登入、登出
const MEMBER_KEY = 'tHerd.member'

// 舊版把憑證放在這裡
const OLD_KEYS = ['accessToken', 'accessExpiresAt', 'refreshToken']

const REFRESH_TIMEOUT = 8000

/** 開網頁時連不上伺服器，隔多久再試一次 */
const RETRY_DELAYS = [3_000, 10_000, 30_000]

let starting: Promise<void> | null = null
let refreshing: Promise<boolean> | null = null

/** 同一個瀏覽器的分頁共用一張續期憑證，續期和登出一次只讓一個分頁做 */
function oneTabAtATime<T>(work: () => Promise<T>): Promise<T> {
  return navigator.locks ? navigator.locks.request('tHerd.refresh', work) : work()
}

export const useAuthStore = defineStore('auth', {
  state: () => ({
    accessToken: '',
    expiresAt: '',
    user: null as Member | null,
    guestId: '',
    endedBy: '' as EndReason | '',
  }),

  getters: {
    isAuthenticated: (state) => !!state.accessToken,
  },

  actions: {
    /** 開網頁時用續期憑證恢復登入。訪客不用等；伺服器沒有回應時先以訪客身分顯示，隔一段時間再試 */
    init(): Promise<void> {
      return (starting ??= (async () => {
        for (const key of OLD_KEYS) {
          localStorage.removeItem(key)
          sessionStorage.removeItem(key)
        }
        window.addEventListener('storage', (event) => this.followOtherTab(event))
        if (localStorage.getItem(MEMBER_KEY) && !(await this.refresh())) this.retryRefresh()
      })())
    },

    async retryRefresh() {
      for (const delay of RETRY_DELAYS) {
        await new Promise((resolve) => setTimeout(resolve, delay))
        // 等的時候已經自己登入，或伺服器說登入過期了
        if (this.isAuthenticated || !localStorage.getItem(MEMBER_KEY)) return
        if (await this.refresh()) return
      }
    },

    /** 登入類端點回傳成功後，存下這個瀏覽器的登入狀態 */
    signIn(result: SignInResult) {
      this.accessToken = result.accessToken ?? ''
      this.expiresAt = result.expiresAt ?? ''
      this.user = result.user ?? null
      this.endedBy = ''
      if (this.user) localStorage.setItem(MEMBER_KEY, this.user.id)
    },

    /** 換一張新的登入憑證；回傳還有沒有登入。連不上伺服器時不算登出，下次再試 */
    refresh(): Promise<boolean> {
      return (refreshing ??= oneTabAtATime(async () => {
        try {
          const { data } = await http.post('/auth/refresh', null, { timeout: REFRESH_TIMEOUT, skipRefresh: true })
          this.signIn(data.data)
          return true
        } catch (error: any) {
          if (error.response?.status === 401) this.end('expired')
          return false
        }
      }).finally(() => {
        refreshing = null
      }))
    },

    /** 要自己帶憑證的連線（聊天室）用：快過期就先換一張 */
    async getFreshToken(): Promise<string> {
      if (this.accessToken && new Date(this.expiresAt).getTime() - Date.now() < 60_000) await this.refresh()
      return this.accessToken
    },

    /** 改過個人資料後重讀，頁首的姓名才會跟著變 */
    async reloadUser() {
      const { data } = await http.get('/auth/me')
      this.user = data.data
    },

    /** 伺服器撤銷成功才清掉畫面，失敗時讓人看得到還沒登出、可以再按一次 */
    logout(): Promise<void> {
      return oneTabAtATime(async () => {
        await http.post('/auth/logout', null, { skipRefresh: true })
        this.end('logout')
      })
    },

    /** 清掉這個瀏覽器的登入狀態與瀏覽紀錄，共用電腦的下一個人才不會看到 */
    end(reason: EndReason) {
      this.endedBy = reason
      this.accessToken = ''
      this.expiresAt = ''
      this.user = null
      if (reason !== 'other-tab') localStorage.removeItem(MEMBER_KEY)
      clearRecentlyViewed()
    },

    followOtherTab(event: StorageEvent) {
      if (event.key !== MEMBER_KEY) return
      if (!event.newValue) {
        if (this.isAuthenticated) this.end('other-tab')
      } else if (!this.isAuthenticated) {
        this.refresh()
      } else if (event.newValue !== this.user?.id) {
        // 另一個分頁換了帳號，畫面上還是前一個會員的資料
        location.reload()
      }
    },

    /** 訪客的編號，由後端放在 cookie；會員的資料跟著帳號，不用編號 */
    async getGuestId(): Promise<string | undefined> {
      if (this.isAuthenticated) return undefined
      if (!this.guestId) {
        const { data } = await http.get('/auth/guest')
        this.guestId = data.data
      }
      return this.guestId
    },
  },
})
