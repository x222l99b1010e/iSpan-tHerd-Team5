import { onBeforeUnmount, onMounted } from 'vue'

/** 從付款頁按上一頁回來時，瀏覽器會還原離開前的畫面，這時要重設按鈕、重讀資料 */
export function usePageRestored(restore) {
  const onPageShow = (event) => event.persisted && restore()
  onMounted(() => window.addEventListener('pageshow', onPageShow))
  onBeforeUnmount(() => window.removeEventListener('pageshow', onPageShow))
}
