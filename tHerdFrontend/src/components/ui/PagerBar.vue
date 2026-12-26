<!-- 上一頁、下一頁與選頁跳頁；只有一頁時不顯示 -->
<template>
  <nav
    v-if="totalPages > 1"
    class="d-flex flex-wrap justify-content-center align-items-center column-gap-4 row-gap-3 mt-4 py-3 text-muted text-nowrap"
    aria-label="分頁"
  >
    <div class="d-flex align-items-center gap-3">
      <button type="button" class="btn btn-sm btn-primary px-3 py-2" :disabled="disabled || page <= 1" @click="emit('change', page - 1)">
        <i class="bi bi-chevron-left"></i> 上一頁
      </button>
      <span>第 {{ page }} / {{ totalPages }} 頁</span>
      <button type="button" class="btn btn-sm btn-primary px-3 py-2" :disabled="disabled || page >= totalPages" @click="emit('change', page + 1)">
        下一頁 <i class="bi bi-chevron-right"></i>
      </button>
    </div>
    <form class="d-flex align-items-center gap-2" @submit.prevent="emit('change', target)">
      <label :for="selectId">共 {{ total }} 筆，跳到</label>
      <select :id="selectId" v-model="target" class="form-select w-auto" :disabled="disabled">
        <option v-for="number in totalPages" :key="number" :value="number">第 {{ number }} 頁</option>
      </select>
      <button class="btn btn-sm btn-primary px-3 py-2" :disabled="disabled || target === page">前往</button>
    </form>
  </nav>
</template>

<script setup>
import { computed, ref, useId, watch } from 'vue'

const props = defineProps({
  page: { type: Number, required: true },
  pageSize: { type: Number, required: true },
  total: { type: Number, required: true },
  disabled: { type: Boolean, default: false },
})
const emit = defineEmits(['change'])

const totalPages = computed(() => Math.ceil(props.total / props.pageSize))
const selectId = useId()
const target = ref(props.page)
watch([() => props.page, totalPages], () => (target.value = props.page))
</script>
