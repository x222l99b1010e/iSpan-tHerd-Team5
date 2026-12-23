<!-- 條款、隱私政策、退貨政策這類文字頁共用的版面 -->
<template>
  <article class="container document">
    <h1 class="h2 fw-bold text-center main-color-green-text">{{ title }}</h1>
    <p v-if="intro" class="text-center text-muted">{{ intro }}</p>
    <div class="card shadow-sm border-0 p-4 mt-4">
      <slot />
    </div>
    <p v-if="updated" class="text-end text-muted small mt-3">最後更新：{{ updated }}</p>
  </article>
</template>

<script setup>
defineProps({
  title: { type: String, required: true },
  intro: { type: String, default: '' },
  updated: { type: String, default: '' },
})
</script>

<style scoped>
.document {
  max-width: 900px;
  line-height: 1.8;
}
.card :deep(h2) {
  margin: 1.5rem 0 0.75rem;
  font-size: 1.15rem;
  font-weight: 700;
}
.card :deep(h2:first-child) {
  margin-top: 0;
}
</style>
