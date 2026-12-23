<!-- 上一頁、下一頁與跳頁；只有一頁時不顯示 -->
<template>
  <nav v-if="totalPages > 1" class="d-flex flex-wrap justify-content-center align-items-center gap-3 mt-4 py-3" aria-label="分頁">
    <button type="button" class="btn btn-sm main-color-green px-3 py-2" :disabled="disabled || page <= 1" @click="go(page - 1)">
      <i class="bi bi-chevron-left"></i> 上一頁
    </button>

    <div class="d-flex align-items-center gap-2 text-muted">
      <span>第</span>
      <input
        v-model.number="input"
        type="number"
        class="form-control form-control-sm text-center page-input"
        aria-label="頁碼"
        min="1"
        :max="totalPages"
        :disabled="disabled"
        @keyup.enter="go(input)"
        @blur="input = page"
      />
      <span>/ {{ totalPages }} 頁</span>
      <span class="ms-2">（共 {{ total }} 筆）</span>
    </div>

    <button type="button" class="btn btn-sm main-color-green px-3 py-2" :disabled="disabled || page >= totalPages" @click="go(page + 1)">
      下一頁 <i class="bi bi-chevron-right"></i>
    </button>
  </nav>
</template>

<script setup>
import { computed, ref, watch } from 'vue'

const props = defineProps({
  page: { type: Number, required: true },
  pageSize: { type: Number, required: true },
  total: { type: Number, required: true },
  disabled: { type: Boolean, default: false },
})
const emit = defineEmits(['change'])

const totalPages = computed(() => Math.ceil(props.total / props.pageSize))
const input = ref(props.page)
watch(
  () => props.page,
  (page) => (input.value = page),
)

function go(target) {
  if (Number.isInteger(target) && target >= 1 && target <= totalPages.value && target !== props.page) emit('change', target)
  else input.value = props.page
}
</script>

<style scoped>
.page-input {
  width: 64px;
  border: 2px solid #dee2e6;
  font-weight: 600;
}
.page-input:focus {
  border-color: rgb(0, 112, 131);
  box-shadow: 0 0 0 0.2rem rgba(0, 112, 131, 0.25);
}
</style>
