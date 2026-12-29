<!-- 品牌頁的分類按鈕，點了看這個品牌在這個分類的商品 -->
<template>
  <nav class="buttons" aria-label="這個品牌的商品分類">
    <router-link v-for="button in buttons" :key="button.productTypeId" :to="linkOf(button)" class="btn btn-sm button">{{ button.text }}</router-link>
  </nav>
</template>

<script setup>
import { categoryLink } from '@/constants/navigation'

const props = defineProps({
  brandId: { type: Number, required: true },
  buttons: { type: Array, required: true },
})

const linkOf = ({ slug }) => ({ ...categoryLink(slug), query: { brands: props.brandId } })
</script>

<style scoped>
.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  justify-content: center;
  padding: 16px;
  background: var(--brand);
  border-radius: var(--radius-sm);
}
/* 底色和後面的主色相反，每一種品牌色都看得出是按鈕 */
.button {
  padding: 6px 14px;
  font-weight: 600;
  color: var(--brand);
  background: var(--on-brand);
  border-radius: 999px;
}
.button:hover {
  color: var(--brand);
  background: color-mix(in srgb, var(--on-brand) 85%, var(--brand));
}
</style>
