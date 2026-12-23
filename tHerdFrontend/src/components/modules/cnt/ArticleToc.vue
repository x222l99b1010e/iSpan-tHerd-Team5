<!-- 文章目錄：捲動時停在頁首下方，並標示目前讀到哪一節 -->
<template>
  <details ref="panel" class="toc rounded-3 mb-4">
    <summary ref="bar" class="d-flex align-items-center gap-2 px-3 py-2">
      <i class="bi bi-list-ul main-color-green-text"></i>
      <span class="main-color-green-text fw-semibold text-nowrap">文章目錄（共 {{ headings.length }} 節）</span>
      <span class="text-muted small text-truncate">{{ current?.text }}</span>
      <i class="bi bi-chevron-down small ms-auto arrow"></i>
    </summary>
    <ul class="list-unstyled px-3 pb-2 mb-0">
      <li v-for="heading in headings" :key="heading.id" :class="{ 'ps-3': heading.level === 3 }">
        <a :href="`#${heading.id}`" :class="{ active: heading === current }" :aria-current="heading === current ? 'location' : undefined" @click.prevent="jump(heading)">{{ heading.text }}</a>
      </li>
    </ul>
  </details>
</template>

<script setup>
import { onBeforeUnmount, onMounted, ref, useTemplateRef } from 'vue'

const props = defineProps({
  /** [{ id, text, level }]，id 是內文標題的 id */
  headings: { type: Array, required: true },
})

const panel = useTemplateRef('panel')
const bar = useTemplateRef('bar')
const current = ref(null)

/** 標題的上緣過了目錄列下方一點，就算讀到那一節 */
const PASSED = 40

function markCurrent() {
  const line = bar.value.getBoundingClientRect().bottom + PASSED
  current.value = props.headings.findLast(({ id }) => document.getElementById(id)?.getBoundingClientRect().top <= line) ?? null
}
onMounted(() => window.addEventListener('scroll', markCurrent, { passive: true }))
onBeforeUnmount(() => window.removeEventListener('scroll', markCurrent))

// 展開的目錄會蓋住內文，跳過去時先收起來
function jump({ id }) {
  panel.value.open = false
  document.getElementById(id)?.scrollIntoView({ behavior: 'smooth' })
}
</script>

<style scoped>
.toc {
  position: sticky;
  top: calc(var(--header-height) + 8px);
  z-index: 5;
  background: #f1f8f8;
  box-shadow: 0 2px 6px rgba(0, 0, 0, 0.08);
}
summary {
  cursor: pointer;
  list-style: none;
}
summary::-webkit-details-marker {
  display: none;
}
.arrow {
  transition: transform 0.2s ease;
}
[open] .arrow {
  transform: rotate(180deg);
}
ul {
  max-height: 50vh;
  overflow-y: auto;
}
a {
  display: block;
  padding: 4px 10px;
  text-decoration: none;
  border-left: 3px solid transparent;
}
a.active {
  font-weight: 600;
  background: #d8f1ef;
  border-left-color: var(--main-color);
}
</style>
