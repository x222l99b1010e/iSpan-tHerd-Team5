import { defineStore } from 'pinia'
import { getCartCount } from '@/api/modules/prod/products'
import { useAuthStore } from '@/stores/auth'

/** 頁首購物車上的件數 */
export const useCartStore = defineStore('cart', {
  state: () => ({ totalCount: 0 }),

  actions: {
    async refreshCartCount() {
      try {
        this.totalCount = await getCartCount(await useAuthStore().ensureGuest())
      } catch {
        // 件數只是提示，讀不到就保留原本的數字
      }
    },
  },
})
