<!-- 一類營養素：實心底色的標題可以收合，內容排成一格一格 -->
<template>
  <section class="group" :style="{ '--group-color': COLORS[index % COLORS.length] }">
    <button type="button" class="title" :aria-expanded="open" @click="$emit('toggle')">
      <span>{{ name }}</span>
      <small>{{ note }}</small>
      <i class="bi ms-auto" :class="open ? 'bi-chevron-down' : 'bi-chevron-right'"></i>
    </button>
    <div v-if="open" class="items"><slot /></div>
  </section>
</template>

<script setup>
import { MAIN_COLOR } from '@/constants/colors'

const COLORS = [MAIN_COLOR, '#005bbb', '#b35c00', '#9a3fa8', '#5f6b6d']

defineProps({
  name: { type: String, required: true },
  /** 標題旁邊的數量 */
  note: { type: String, default: '' },
  /** 第幾類，決定顏色 */
  index: { type: Number, default: 0 },
  open: { type: Boolean, default: false },
})
defineEmits(['toggle'])
</script>

<style scoped>
.group {
  margin-bottom: 1.25rem;
  overflow: hidden;
  border: 1px solid color-mix(in srgb, var(--group-color) 45%, #fff);
  border-radius: var(--radius);
}
/* 標題用實心的底色和大字，和下面的內容分出層次 */
.title {
  display: flex;
  align-items: center;
  gap: 1rem;
  width: 100%;
  padding: 0.7rem 1.25rem;
  font-size: 1.3rem;
  font-weight: 700;
  color: #fff;
  text-align: left;
  background: linear-gradient(100deg, color-mix(in srgb, var(--group-color) 82%, #000), var(--group-color));
  border: 0;
}
.title:hover {
  filter: brightness(1.12);
}
.title small {
  font-size: 0.95rem;
  font-weight: 400;
}

/* 每一格同樣寬，最後面的單位或含量靠右對齊 */
.items {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(230px, 1fr));
  gap: 0.75rem;
  padding: 1rem;
}
:slotted(.item) {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  padding: 0.7rem 1rem;
  font-size: 1.1rem;
  background: color-mix(in srgb, var(--group-color) 9%, #fff);
  border: 1px solid color-mix(in srgb, var(--group-color) 28%, #fff);
  border-radius: var(--radius-sm);
}

@media (max-width: 575.98px) {
  .items {
    grid-template-columns: 1fr 1fr;
    gap: 0.5rem;
    padding: 0.75rem;
  }
  :slotted(.item) {
    flex-wrap: wrap;
    gap: 0.25rem 0.5rem;
    padding: 0.6rem;
    font-size: 1rem;
  }
}
</style>
