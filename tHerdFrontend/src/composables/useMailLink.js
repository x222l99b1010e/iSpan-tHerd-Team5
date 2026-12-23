import { useRoute } from 'vue-router'

/**
 * 信件連結帶來的帳號與憑證，放在網址的「#」後面。讀完就從網址拿掉，不留在瀏覽紀錄。
 * 連結不完整時回 null
 */
export function useMailLink() {
  const route = useRoute()
  const values = new URLSearchParams(route.hash.slice(1))
  const link = { userId: values.get('userId'), token: values.get('token') }
  if (route.hash) window.history.replaceState(window.history.state, '', route.path)
  return link.userId && link.token ? link : null
}
