import { computed, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { usePagedList } from '@/composables/usePagedList'
import { pageOf } from '@/utils/routeQuery'

/**
 * 頁碼與條件放在網址上的分頁清單，從明細按上一頁回來時還在原本的位置
 * @param {string | (() => string)} url
 * @param {() => object} params 除了頁碼以外的查詢條件，從網址讀出來
 * @param {string} failText 後端沒有給原因時顯示的文字
 */
export function useRoutedList(url, params = () => ({}), failText = undefined) {
  const route = useRoute()
  const pageName = route.name
  const router = useRouter()
  const { paged, loading, errorText, load } = usePagedList(url, params, failText)

  const page = computed(() => pageOf(route.query))
  const reload = () => load(page.value)

  /** 改網址上的條件，換條件時從第一頁開始；空的條件和第一頁不放進網址 */
  function go(changes) {
    const query = { ...route.query, page: 1, ...changes }
    if (query.page === 1) delete query.page
    for (const key of Object.keys(query)) if (query[key] === null || query[key] === '') delete query[key]
    return router.push({ query })
  }

  const ready = reload()
  watch(
    () => JSON.stringify([page.value, typeof url === 'function' && url(), params()]),
    () => {
      // 換到別的頁面時網址也會變，不用重讀
      if (route.name === pageName) reload()
    },
  )

  return { paged, loading, errorText, reload, go, ready }
}
