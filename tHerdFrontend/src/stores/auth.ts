// /src/stores/auth.ts
import { defineStore } from 'pinia';
import { http } from '@/api/http';

export interface MeDto {
  id: string
  email: string
  name: string
  userNumberId: number
  roles: string[]
}

const TOKEN_KEYS = ['accessToken', 'accessExpiresAt', 'refreshToken']

// 登入時取消「記住我」，token 放在 sessionStorage（關掉分頁就沒了）；其他情況放 localStorage。
// 讀取兩邊都找，寫入（續期）時寫回原本放的那一邊，清除時兩邊都清。
function readStored(key: string): string {
  return localStorage.getItem(key) ?? sessionStorage.getItem(key) ?? ''
}
function currentTokenStorage(): Storage {
  return !localStorage.getItem('accessToken') && sessionStorage.getItem('accessToken')
    ? sessionStorage
    : localStorage
}

export const useAuthStore = defineStore('auth', {
  state: () => ({
    accessToken: '' as string,
    accessExpiresAt: '' as string,
    refreshToken: '' as string,
    user: null as MeDto | null,
    guestId: '' as string, 
    _loadedFromStorage: false,   // 已載入 localStorage？
    isReady: false,              // 前端可用的「初始化完成」旗標
  }),

  getters: {
    isAuthenticated: (s) => !!s.accessToken, //（必要時可加入 expiresAt 檢查）
  },

  actions: {
    loadFromStorage() {
      if (this._loadedFromStorage) return
      this.accessToken = readStored('accessToken')
      this.accessExpiresAt = readStored('accessExpiresAt')
      this.refreshToken = readStored('refreshToken')
      this._loadedFromStorage = true
      // ★ 同步 axios 預設標頭（避免第一個請求來得比攔截器還早的邊緣狀況）
  if (this.accessToken) {
    http.defaults.headers.common.Authorization = `Bearer ${this.accessToken}`
  } else {
    delete http.defaults.headers.common.Authorization
  }
    },

    setTokenPair(accessToken: string, accessExpiresAt: string, refreshToken?: string) {
      if (!accessToken || !accessExpiresAt) return
      const storage = currentTokenStorage()
      this.accessToken = accessToken
      this.accessExpiresAt = accessExpiresAt
      if (refreshToken) {
        this.refreshToken = refreshToken
        storage.setItem('refreshToken', refreshToken)
      }
      storage.setItem('accessToken', accessToken)
      storage.setItem('accessExpiresAt', accessExpiresAt)
      http.defaults.headers.common.Authorization = `Bearer ${accessToken}`
    },

    clear() {
      this.accessToken = ''
      this.accessExpiresAt = ''
      this.refreshToken = ''
      this.user = null
      for (const k of TOKEN_KEYS) {
        localStorage.removeItem(k)
        sessionStorage.removeItem(k)
      }
      delete http.defaults.headers.common.Authorization
    },

    async loginWithExternalToken(
  token: string,
  opts: { rememberMe?: boolean; refreshToken?: string | null; accessTokenExpiresAt?: string | null } = {}
) {
  const rememberMe = opts.rememberMe !== false; // 預設 true
  const storage = rememberMe ? localStorage : sessionStorage;
  const otherStorage = rememberMe ? sessionStorage : localStorage;

  // 狀態
  this.accessToken = token;
  if (opts.accessTokenExpiresAt) this.accessExpiresAt = opts.accessTokenExpiresAt;
  if (opts.refreshToken) this.refreshToken = opts.refreshToken;

  // 持久化（沿用你原本的 key 命名：accessToken / accessExpiresAt / refreshToken）
  storage.setItem('accessToken', token);
  if (opts.accessTokenExpiresAt) storage.setItem('accessExpiresAt', opts.accessTokenExpiresAt);
  if (opts.refreshToken) storage.setItem('refreshToken', opts.refreshToken);

  // 清掉另一個儲存區，避免兩邊同時殘留舊值
  otherStorage.removeItem('accessToken');
  otherStorage.removeItem('accessExpiresAt');
  otherStorage.removeItem('refreshToken');

  // 設定 http Authorization header
  http.defaults.headers.common.Authorization = `Bearer ${token}`;

  // 取使用者資料（失敗不拋錯，交給後續流程處理）
  try {
    const { data } = await http.get('/auth/me');
    this.user = data;
  } catch {
    this.user = null;
  }
},

async ensureGuest() {
      if (this.guestId) return this.guestId
      // 這一請求會讓後端建立/讀取 Session，回傳 guestId
      const { data } = await http.get('/auth/guest')
      this.guestId = data.guestId
      return this.guestId
    },

    // ★ 取得/快取目前登入者
     async ensureUser(force = false) {
      if (!this.isAuthenticated) {
        this.user = null
        return null
      }
      if (this.user && !force) return this.user
      const { data } = await http.get<MeDto>('/auth/me')  // 攔截器會自動帶 Authorization
      this.user = data
      return data
    },

   // 供攔截器呼叫的刷新：只管 token，不變動 user
    async refresh() {
      if (!this.refreshToken) throw new Error('No refresh token')
      const { data } = await http.post<{ accessToken: string; accessExpiresAt: string; refreshToken: string }>(
        '/auth/refresh',
        { refreshToken: this.refreshToken }
      )
      this.setTokenPair(data.accessToken, data.accessExpiresAt, data.refreshToken)
      return data.accessToken
    },

    // ★ 新增：正式登入
    async login(
  email: string,
  password: string,
  opts?: { recaptchaToken?: string; rememberMe?: boolean }
) {
  const payload: any = { email, password };
  if (opts?.recaptchaToken) payload.recaptchaToken = opts.recaptchaToken;
  if (typeof opts?.rememberMe === 'boolean') payload.rememberMe = opts.rememberMe;

  const { data } = await http.post('/auth/login', payload);

  if (data.refreshToken) this.setTokenPair(data.accessToken, data.accessExpiresAt, data.refreshToken);
  else this.setTokenPair(data.accessToken, data.accessExpiresAt);

  if (data.user) this.user = data.user;
  else await this.ensureUser(true);
  return data;
},

    async logout() {
      try {
        if (this.refreshToken) {
          await http.post('/auth/logout', { refreshToken: this.refreshToken })
        }
      } catch {
        // 後端已過期/撤銷也無妨
      } finally {
        this.clear()
      }
    },

    // ★ 新增：一次性初始化（頁面啟動或守門員等到它完成）
    async init() {
      if (this.isReady) return
      this.loadFromStorage()
      try {
        if (this.accessToken) {
          // 有 token 時嘗試拉一次 /auth/me（失敗就交給攔截器處理 refresh/清空）
          await this.ensureUser()
        } else {
          this.user = null
                // ★ 未登入就確保建立/讀取 guest Session
      await this.ensureGuest()
        }
      } catch {
        // 不拋錯，交給路由守門員處理導向
      } finally {
        this.isReady = true
      }
    },

    // ★ 開發專用：向後端拿固定測試 token
  async devLogin() {
  // const res = await http.post('/auth/dev-token');
  // console.log('[DEV-LOGIN payload]', res.data, Object.keys(res.data));
  // const { accessToken, accessExpiresAt } = res.data; // 先假設是這兩個鍵
  // if (!accessToken || !accessExpiresAt) {
  //   throw new Error('Bad payload: ' + JSON.stringify(res.data));
  // }
  // this.setToken(accessToken, accessExpiresAt);
  // return res.data;
  const { data } = await http.post<{
        accessToken: string
        accessExpiresAt: string
        refreshToken?: string
        user?: MeDto
      }>('/auth/dev-token')
      this.setTokenPair(data.accessToken, data.accessExpiresAt, data.refreshToken)
      if (data.user) this.user = data.user
      return data
    }, 
  },
});
