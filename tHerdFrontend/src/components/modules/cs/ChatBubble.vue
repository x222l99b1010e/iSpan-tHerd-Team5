<!-- 對話裡的一則訊息，自己說的靠右 -->
<template>
  <div class="mb-3" :class="{ 'text-end': isMine }">
    <div class="bubble" :class="isMine ? 'is-mine' : 'bg-white border'"><slot /></div>
    <div class="text-muted small mt-1">{{ isMine ? '' : '客服　' }}{{ formatDateTime(time) }}</div>
  </div>
</template>

<script setup>
import { formatDateTime } from '@/utils/dateFormat'

defineProps({
  isMine: { type: Boolean, required: true },
  time: { type: String, required: true },
})
</script>

<style scoped>
.bubble {
  display: inline-block;
  max-width: 85%;
  padding: 0.5rem 0.875rem;
  overflow-wrap: anywhere;
  text-align: left;
  white-space: pre-line;
  border-radius: var(--radius);
}
.is-mine {
  color: #fff;
  background: var(--main-color);
}
/* 客服回覆的 HTML 自己有段落 */
.bubble > :deep(div) {
  white-space: normal;
}
.bubble :deep(p:last-child) {
  margin-bottom: 0;
}
</style>
