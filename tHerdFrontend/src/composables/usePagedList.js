import { ref } from 'vue'
import { http, errorText as messageOf } from '@/api/http'

/**
 * 由後端分頁的清單
 * @param {string | (() => string)} url 網址會跟著頁面改變時給函式
 * @param {() => object} params 除了頁碼以外的查詢條件
 * @param {string} failText 後端沒有給原因時顯示的文字
 */
export function usePagedList(url, params = () => ({}), failText = '讀取失敗') {
  const paged = ref({ items: [], page: 1, pageSize: 10, total: 0 })
  const loading = ref(false)
  const errorText = ref('')
  let latest = 0

  async function load(page = 1) {
    const current = ++latest
    loading.value = true
    errorText.value = ''
    try {
      const { data } = await http.get(typeof url === 'function' ? url() : url, { params: { ...params(), page } })
      if (current === latest) paged.value = data.data
    } catch (err) {
      if (current === latest) errorText.value = messageOf(err, `${failText}，請稍後再試`)
    } finally {
      if (current === latest) loading.value = false
    }
  }

  return { paged, loading, errorText, load }
}
