<!-- 頁面各區塊的標題，右邊是一條刻度線。要放「查看全部」這類連結時用插槽，會靠右對齊 -->
<template>
  <div class="heading mb-4">
    <h2 class="h3 page-title mb-0">{{ title }}</h2>
    <div class="ruler flex-fill" aria-hidden="true"></div>
    <slot />
  </div>
</template>

<script setup>
defineProps({ title: { type: String, required: true } })
</script>

<style scoped>
.heading {
  display: flex;
  gap: 1.25rem;
  align-items: flex-end;
}
.ruler {
  margin-bottom: 0.35rem;
  color: #8fb8bf;
  mask-image: linear-gradient(90deg, #000, transparent 62%);
}
</style>
