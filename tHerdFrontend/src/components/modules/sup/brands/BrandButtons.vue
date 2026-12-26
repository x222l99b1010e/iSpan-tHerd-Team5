<!-- 品牌頁的分類按鈕，點了看這個品牌在這個分類的商品 -->
<template>
  <nav class="buttons" aria-label="這個品牌的商品分類">
    <router-link v-for="button in buttons" :key="button.productTypeId" :to="linkOf(button)" class="button">{{ button.text }}</router-link>
  </nav>
</template>

<script setup>
const props = defineProps({
  brandId: { type: Number, required: true },
  buttons: { type: Array, required: true },
})

const linkOf = ({ slug }) => ({ name: 'product-type-search', params: { slug }, query: { brands: props.brandId } })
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
.button {
  padding: 6px 14px;
  font-size: 0.9rem;
  font-weight: 600;
  color: var(--on-brand);
  text-decoration: none;
  border: 1px solid currentColor;
  border-radius: 999px;
  transition: all 0.2s ease;
}
.button:hover {
  color: #1f2937;
  background: var(--pale);
  border-color: #f8f9fa;
}
</style>
