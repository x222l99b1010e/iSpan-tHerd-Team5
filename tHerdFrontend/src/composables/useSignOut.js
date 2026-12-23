import { useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import { useAuthStore } from '@/stores/auth'

/** 登出：先確認，後端撤銷登入後回首頁 */
export function useSignOut() {
  const auth = useAuthStore()
  const router = useRouter()

  return async function signOut() {
    try {
      await ElMessageBox.confirm('確定要登出嗎？', '登出', { confirmButtonText: '登出', cancelButtonText: '取消' })
    } catch {
      return
    }
    try {
      await auth.logout()
    } catch {
      ElMessage.error('登出沒有完成，請檢查網路後再試一次')
      return
    }
    ElMessage.success('已經登出')
    router.replace({ name: 'home' })
  }
}
