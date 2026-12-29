import { defineStore } from 'pinia'
import { getCartCount } from '@/api/modules/prod/products'
import { useAuthStore } from '@/stores/auth'

let latest = 0

/** 頁首購物車上的件數 */
export const useCartStore = defineStore('cart', {
  state: () => ({ totalCount: 0 }),

  actions: {
    async refreshCartCount() {
      const current = ++latest
      try {
        const count = await getCartCount(await useAuthStore().getGuestId())
        // 比較早送出的可能比較晚回來，只用最後一次的
        if (current === latest) this.totalCount = count
      } catch {
        // 件數只是提示，讀不到就保留原本的數字
      }
    },
  },
})
