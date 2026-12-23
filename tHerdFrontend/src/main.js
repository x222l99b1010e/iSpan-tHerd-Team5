import './assets/main.css'
import 'bootstrap/dist/css/bootstrap.min.css'
import 'bootstrap'
import 'bootstrap-icons/font/bootstrap-icons.css'

import { createApp, watch } from 'vue'
import { createPinia } from 'pinia'
import VueGoogleMaps from '@fawmi/vue-google-maps'
import ElementPlus, { ElMessage } from 'element-plus'
import 'element-plus/dist/index.css'
import Notiwind from 'notiwind'

import App from './App.vue'
import router from './router'
import { http } from '@/api/http'
import { useAuthStore } from '@/stores/auth'

// 假資料只在本機開發有，正式版不會打包進去
if (import.meta.env.DEV && import.meta.env.VITE_ENABLE_MOCK === 'true') {
  const { initializeMocks } = await import('./services/mocks')
  initializeMocks()
}

const app = createApp(App)
app.use(createPinia())
app.use(VueGoogleMaps, {
  load: {
    key: import.meta.env.VITE_GOOGLE_MAPS_KEY,
    language: 'zh-TW',
    v: 'weekly',
    loading: 'async',
    libraries: 'places',
  },
})
app.use(ElementPlus)
app.use(Notiwind)

const auth = useAuthStore()
await auth.init()

if (import.meta.env.DEV) {
  window.__http = http
  window.__auth = auth
  // 開網頁就登入後端 DevAuth:Email 的測試帳號，設定方式見 .env.example
  if (import.meta.env.VITE_DEV_AUTO_LOGIN === 'true' && !auth.isAuthenticated) {
    try {
      const { data } = await http.post('/auth/dev-token')
      auth.signIn(data.data)
    } catch (error) {
      console.error('開發用自動登入失敗，請確認後端的 DevAuth:Enabled 與 DevAuth:Email', error)
    }
  }
}

const needsSignIn = (route) => route.matched.some((record) => record.meta.requiresAuth)
const signInPage = (route) => ({ name: 'userlogin', query: { redirect: route.fullPath } })

router.beforeEach((to) => (needsSignIn(to) && !auth.isAuthenticated ? signInPage(to) : true))

// 登入在背景結束（過期、改了密碼，或在別的分頁登出）：說明原因，並離開會員才能看的頁面
watch(
  () => auth.isAuthenticated,
  (isSignedIn) => {
    if (isSignedIn || auth.endedBy === 'logout') return
    ElMessage.warning(auth.endedBy === 'other-tab' ? '您已經在其他分頁登出' : '登入已過期，請重新登入')
    const current = router.currentRoute.value
    if (needsSignIn(current)) router.replace(signInPage(current))
  },
)

// 守門員註冊好才啟用路由，第一次進站的頁面也會被檢查
app.use(router)
app.mount('#app')
