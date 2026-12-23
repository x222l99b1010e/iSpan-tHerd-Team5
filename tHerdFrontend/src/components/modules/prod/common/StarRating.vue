<!-- 顯示星等，最小單位是半顆 -->
<template>
  <span class="star-rating" role="img" :aria-label="`${rating} 顆星，滿分 5 顆`">
    <i v-for="i in 5" :key="i" class="bi text-warning" :class="iconOf(i)"></i>
  </span>
</template>

<script setup>
const props = defineProps({ rating: { type: Number, default: 0 } })

const iconOf = (i) => (props.rating >= i ? 'bi-star-fill' : props.rating >= i - 0.5 ? 'bi-star-half' : 'bi-star')
</script>

<style scoped>
.star-rating {
  display: inline-flex;
  gap: 2px;
}
</style>
