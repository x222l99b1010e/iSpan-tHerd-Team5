import { useRoute, useRouter } from 'vue-router'

/**
 * 信件連結帶來的帳號與憑證，放在網址的「#」後面。讀完就從網址拿掉，不留在瀏覽紀錄。
 * 連結不完整時回 null
 */
export function useMailLink() {
  const route = useRoute()
  const router = useRouter()
  const values = new URLSearchParams(route.hash.slice(1))
  const link = { userId: values.get('userId'), token: values.get('token') }
  // 要經過 vue-router：自己改網址的話，它離開這一頁時會把原本的網址寫回去，按上一頁又看得到
  if (route.hash) router.replace(route.path)
  return link.userId && link.token ? link : null
}
