import { ref } from 'vue'
import { errorText } from '@/api/http'
import { addToCart as send } from '@/api/modules/prod/products'
import { useAuthStore } from '@/stores/auth'
import { useCartStore } from '@/composables/modules/prod/cartStore'
import { toast, error as showError } from '@/utils/sweetalert'

export function useAddToCart() {
  const auth = useAuthStore()
  const cart = useCartStore()
  /** 送出中，按鈕要停用 */
  const adding = ref(false)

  /**
   * 送出中再按一次不會重複加入
   * @param {number} skuId
   * @param {string} name 成功訊息裡的商品名稱
   */
  async function addToCart(skuId, name, qty = 1) {
    if (adding.value) return
    adding.value = true
    try {
      await send({ skuId, qty, sessionId: await auth.ensureGuest() })
      cart.refreshCartCount()
      toast(`已加入購物車：${name} x ${qty}`, 'success', 2000)
    } catch (err) {
      showError(errorText(err, '加入購物車失敗，請稍後再試'))
    } finally {
      adding.value = false
    }
  }
  return { adding, addToCart }
}
