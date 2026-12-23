import { useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { confirm, errorToast, toast } from '@/utils/sweetalert'

/** 登出：先確認，後端撤銷登入後回首頁 */
export function useSignOut() {
  const auth = useAuthStore()
  const router = useRouter()

  return async function signOut() {
    if (!(await confirm('確定要登出嗎？', '登出', { confirmText: '登出' }))) return
    try {
      await auth.logout()
    } catch {
      errorToast('登出沒有完成，請檢查網路後再試一次')
      return
    }
    toast('已經登出')
    router.replace({ name: 'home' })
  }
}
