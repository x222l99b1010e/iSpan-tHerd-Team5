import { createRouter, createWebHistory, START_LOCATION } from 'vue-router'
import SiteLayout from '@/components/layout/SiteLayout.vue'
import { setPageTitle } from '@/composables/usePageTitle'
import { setNoindex } from '@/utils/robots'

// 各模組的路由。meta.standalone 的頁面自成一頁，不放在有頁首、頁尾的 SiteLayout 裡
const modules = import.meta.glob('./!(index).js', { eager: true })
const moduleRoutes = Object.values(modules).flatMap((module) => module.default)
const standaloneRoutes = moduleRoutes.filter((route) => route.meta?.standalone)
const pageRoutes = moduleRoutes.filter((route) => !route.meta?.standalone)

const routes = [
  ...standaloneRoutes,
  {
    path: '/',
    component: SiteLayout,
    children: [
      {
        path: '',
        name: 'home',
        component: () => import('@/pages/home/HomePage.vue'),
      },
      ...pageRoutes,
      {
        path: ':pathMatch(.*)*',
        name: 'not-found',
        component: () => import('@/pages/common/NotFound.vue'),
        meta: { title: '找不到頁面', noindex: true },
      },
    ],
  },
]

const WAIT_LIMIT = 2000

/** 讓開固定在上方的頁首，高度設定在 main.css */
const headerOffset = () => parseFloat(getComputedStyle(document.documentElement).scrollPaddingTop) || 0

/** 內容要等資料讀完才夠高，太早捲會停在半路 */
async function waitForHeight(top) {
  const deadline = Date.now() + WAIT_LIMIT
  while (document.documentElement.scrollHeight < top + window.innerHeight && Date.now() < deadline) {
    await new Promise((resolve) => setTimeout(resolve, 50))
  }
}

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes,
  // Bootstrap 讓捲動都有動畫。換頁要直接到位，只有頁內移動保留動畫
  async scrollBehavior(to, from, savedPosition) {
    if (savedPosition) {
      await waitForHeight(savedPosition.top)
      return { ...savedPosition, behavior: 'instant' }
    }
    if (to.hash) return { el: to.hash, top: headerOffset() }
    if (to.path === from.path && to.meta.keepScroll) return false

    const list = to.path === from.path && to.query.page !== from.query.page && document.querySelector('[data-paged-list]')
    return list ? { el: list, top: headerOffset() } : { top: 0, behavior: 'instant' }
  },
})

router.afterEach((to, from, failure) => {
  if (failure || to.path === from.path) return
  setPageTitle(to.meta.title)
  // 要登入的頁面會轉到登入頁，登入頁屬於 standalone
  setNoindex(Boolean(to.meta.noindex || to.meta.requiresAuth || to.meta.standalone))
})

// 網站更新後，舊分頁要的程式檔已經不在，換頁會沒有反應；改成整頁重新載入，拿到新版
router.onError((error, to, from) => {
  console.error('換頁失敗', error)
  if (from !== START_LOCATION) window.location.assign(router.resolve(to).href)
})

export default router
