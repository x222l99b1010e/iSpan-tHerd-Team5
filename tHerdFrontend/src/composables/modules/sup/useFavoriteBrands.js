import { ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { errorText } from '@/api/http'
import { getFavoriteBrandIds, setBrandFavorite } from '@/api/modules/sup/brands'
import { useAuthStore } from '@/stores/auth'
import { toast } from '@/utils/sweetalert'

/** 自己收藏的品牌。沒有登入時是空的，按收藏會帶去登入 */
export function useFavoriteBrands() {
  const auth = useAuthStore()
  const route = useRoute()
  const router = useRouter()
  const ids = ref(new Set())

  watch(
    () => auth.isAuthenticated,
    async (isSignedIn) => {
      ids.value = new Set()
      if (!isSignedIn) return
      try {
        ids.value = new Set(await getFavoriteBrandIds())
      } catch (err) {
        toast(errorText(err, '讀不到收藏的品牌'), 'error')
      }
    },
    { immediate: true },
  )

  async function toggle(brandId) {
    if (!auth.isAuthenticated) {
      router.push({ name: 'userlogin', query: { redirect: route.fullPath } })
      return
    }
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

  return { ids, toggle }
}
