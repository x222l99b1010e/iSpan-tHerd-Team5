import { useRouter } from 'vue-router'

/** 從清單點進來的就回到原本的位置，保留條件與頁碼；其他地方來的到清單第一頁 */
export function useBackToList(name) {
  const router = useRouter()
  return () => {
    const list = router.resolve({ name }).path
    if (String(window.history.state?.back ?? '').split('?')[0] === list) router.back()
    else router.push(list)
  }
}
