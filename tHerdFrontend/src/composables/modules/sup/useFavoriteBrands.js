import { ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { errorText } from '@/api/http'
import { getFavoriteBrandIds, setBrandFavorite } from '@/api/modules/sup/brands'
import { useSignInLinks } from '@/composables/useSignInLinks'
import { useAuthStore } from '@/stores/auth'
import { toast } from '@/utils/sweetalert'

/** 自己收藏的品牌。沒有登入時是空的，按收藏會帶去登入 */
export function useFavoriteBrands() {
  const auth = useAuthStore()
  const { signIn } = useSignInLinks()
  const router = useRouter()
  const ids = ref(new Set())
  /** 'loading'、'failed'、'ready' */
  const state = ref('ready')

  async function load() {
    ids.value = new Set()
    state.value = 'ready'
    if (!auth.isAuthenticated) return
    state.value = 'loading'
    try {
      ids.value = new Set(await getFavoriteBrandIds())
      state.value = 'ready'
    } catch (err) {
      state.value = 'failed'
      toast(errorText(err, '讀不到收藏的品牌'), 'error')
    }
  }
  watch(() => auth.isAuthenticated, load, { immediate: true })

  async function toggle(brandId) {
    if (!auth.isAuthenticated) {
      router.push(signIn.value)
      return
    }
    // 還不知道有沒有收藏過，先讀清楚再決定是加入還是取消
    if (state.value === 'failed') await load()
    if (state.value !== 'ready') return
    const on = !ids.value.has(brandId)
    try {
      const { data } = await setBrandFavorite(brandId, on)
      if (on) ids.value.add(brandId)
      else ids.value.delete(brandId)
      toast(data.message)
    } catch (err) {
      toast(errorText(err, '收藏失敗，請稍後再試'), 'error')
    }
  }

  return { ids, state, load, toggle }
}
