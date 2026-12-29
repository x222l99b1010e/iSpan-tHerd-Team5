<!-- 品牌折扣後大約多少。結帳時和優惠券選折比較多的一種，所以不直接改價格 -->
<template>
  <p v-if="price !== null" class="brand-price number mb-0">品牌 {{ foldText(rate) }}，<span class="text-nowrap">結帳約 {{ formatPrice(price) }}</span></p>
</template>

<script setup>
import { foldText, formatPrice } from '@/utils/productUtils'

defineProps({
  /** 0.8 是 8 折；沒有折扣時兩個都是 null */
  rate: { type: Number, default: null },
  price: { type: Number, default: null },
})
</script>

<style scoped>
.brand-price {
  font-size: 0.9rem;
  font-weight: 600;
  color: #146c43;
}
</style>
