import { computed } from 'vue'
import { useRoute } from 'vue-router'

const SIGN_IN_PAGES = ['userlogin', 'userregister', 'userforgot', 'userresetpassword', 'userconfirmemail', 'userlogincallback']

/** 從登入、註冊、忘記密碼的另一頁過來時，剛才打的電子郵件（放在瀏覽紀錄的 state，不會出現在網址） */
export const typedEmail = () => (typeof history.state?.email === 'string' ? history.state.email : '')

/** 登入與註冊的連結，登入後回到現在這一頁。在登入、註冊這幾頁之間切換時，沿用原本要回去的頁面 */
export function useSignInLinks() {
  const route = useRoute()
  const query = computed(() => {
    const back = SIGN_IN_PAGES.includes(route.name) ? route.query.redirect : route.fullPath
    return back ? { redirect: back } : {}
  })
  return {
    signIn: computed(() => ({ name: 'userlogin', query: query.value })),
    register: computed(() => ({ name: 'userregister', query: query.value })),
    forgot: computed(() => ({ name: 'userforgot', query: query.value })),
  }
}
