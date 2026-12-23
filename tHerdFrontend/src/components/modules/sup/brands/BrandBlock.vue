<!-- 版面上的一塊：重點說明或文章，內容由後台的品牌版面編輯 -->
<template>
  <section class="block">
    <h2 class="h4 mb-3">{{ title }}</h2>
    <!-- eslint-disable-next-line vue/no-v-html -->
    <div class="content" v-html="safeHtml(content, { rich: true })"></div>
  </section>
</template>

<script setup>
import { safeHtml } from '@/utils/safeHtml'

defineProps({
  title: { type: String, required: true },
  content: { type: String, required: true },
})
</script>

<style scoped>
.block {
  padding: 1.5rem;
  overflow-x: auto;
  background: #f8f9fa;
  border-radius: 0.375rem;
}
.content :deep(img),
.content :deep(video) {
  max-width: 100%;
  height: auto;
  border-radius: 0.25rem;
}
.content :deep(ul) {
  padding-left: 1.25rem;
}
.content :deep(li) {
  margin-bottom: 0.25rem;
}
.content :deep(li)::marker {
  color: var(--brand);
}

/* 內容來自 Bootstrap 的折疊元件時全部展開 */
.content :deep(.accordion-collapse) {
  display: block;
  visibility: visible;
}
.content :deep(.two-column-container) {
  display: flex;
  flex-wrap: wrap;
  gap: 1.5rem;
}
.content :deep(.two-column-container .column) {
  flex: 1 1 300px;
}
</style>
