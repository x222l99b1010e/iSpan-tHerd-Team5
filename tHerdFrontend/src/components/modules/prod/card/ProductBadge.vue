<!-- 商品標籤。文字是後台設定的名稱，顏色看代碼 -->
<template>
  <span class="product-badge" :class="PRODUCT_BADGES[badge]?.color ?? 'gray'">{{ name }}</span>
</template>

<script setup>
import { PRODUCT_BADGES } from '@/constants/productBadges'

defineProps({
  badge: { type: String, required: true },
  name: { type: String, required: true },
})
</script>

<style scoped>
.product-badge {
  display: inline-block;
  padding: 0.25rem 0.5rem;
  border-radius: 4px;
  font-size: 0.75rem;
  font-weight: bold;
  color: #fff;
}
.red {
  background-color: #dc3545;
}
.green {
  background-color: #1f7a34;
}
.blue {
  background-color: #2f6bc4;
}
.coral {
  background-color: #c4472a;
}
.gray {
  background-color: #6c757d;
}
</style>
