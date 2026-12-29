<!-- 搜尋常見問題的輸入框，邊打邊列出建議 -->
<template>
  <form ref="box" class="position-relative" role="search" @submit.prevent="submit" @focusout="closeWhenLeaving">
    <div class="input-group">
      <input
        v-model="input"
        type="search"
        class="form-control"
        placeholder="輸入想問的事，例如「退款」"
        aria-label="搜尋常見問題"
        maxlength="100"
        role="combobox"
        autocomplete="off"
        :aria-expanded="open"
        :aria-controls="listId"
        :aria-activedescendant="active >= 0 ? `${listId}-${active}` : undefined"
        @input="suggest"
        @keydown="moveByKey"
      />
      <button class="btn btn-primary px-4">搜尋</button>
    </div>
    <ul v-if="open" :id="listId" class="suggestions list-unstyled bg-white border rounded-3 shadow-sm mb-0" role="listbox" aria-label="建議的常見問題" @mouseleave="active = -1">
      <li
        v-for="(faq, index) in suggestions"
        :id="`${listId}-${index}`"
        :key="faq.faqId"
        role="option"
        class="px-3 py-2"
        :class="{ 'is-active': index === active }"
        :aria-selected="index === active"
        @mousedown.prevent="pick(faq)"
        @mouseenter="active = index"
      >
        <span class="fw-semibold">{{ faq.title }}</span>
        <small class="d-block text-muted">{{ faq.categoryName }}</small>
      </li>
    </ul>
  </form>
</template>

<script setup>
import { computed, onBeforeUnmount, ref, useId, watch } from 'vue'
import { searchFaqs } from '@/api/modules/cs/faqs'

const DELAY_MS = 250
const MAX_SUGGESTIONS = 6

const props = defineProps({
  keyword: { type: String, default: '' },
})
const emit = defineEmits(['search', 'pick'])

const listId = useId()
const box = ref(null)
const input = ref('')
const suggestions = ref([])
const active = ref(-1)
const open = computed(() => suggestions.value.length > 0)

let timer = 0
let request = null

function close() {
  clearTimeout(timer)
  request?.abort()
  suggestions.value = []
  active.value = -1
}

watch(
  () => props.keyword,
  (keyword) => {
    input.value = keyword
    close()
  },
  { immediate: true },
)
onBeforeUnmount(close)

function suggest() {
  clearTimeout(timer)
  request?.abort()
  const keyword = input.value.trim()
  if (!keyword) return close()
  timer = setTimeout(async () => {
    request = new AbortController()
    try {
      suggestions.value = await searchFaqs(keyword, MAX_SUGGESTIONS, request.signal)
      active.value = -1
    } catch {
      // 建議只是輔助，沒有拿到就不顯示，按搜尋時才說明失敗原因
    }
  }, DELAY_MS)
}

function moveByKey(event) {
  if (!open.value) return
  const count = suggestions.value.length
  if (event.key === 'ArrowDown') active.value = (active.value + 1) % count
  else if (event.key === 'ArrowUp') active.value = (active.value <= 0 ? count : active.value) - 1
  else if (event.key === 'Escape') close()
  else return
  event.preventDefault()
}

function submit() {
  if (active.value >= 0) return pick(suggestions.value[active.value])
  close()
  emit('search', input.value.trim())
}

function pick(faq) {
  close()
  emit('pick', faq)
}

function closeWhenLeaving(event) {
  if (!box.value.contains(event.relatedTarget)) close()
}
</script>

<style scoped>
.suggestions {
  position: absolute;
  z-index: 1000;
  width: 100%;
  max-height: 320px;
  overflow: auto;
}
.suggestions li {
  cursor: pointer;
}
.suggestions .is-active {
  background: var(--pale);
}
</style>
