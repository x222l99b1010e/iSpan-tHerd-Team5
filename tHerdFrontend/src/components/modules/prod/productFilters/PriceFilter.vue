<template>
  <fieldset class="mb-4">
    <legend class="fs-6 fw-bold">價格</legend>
    <div class="d-flex align-items-center gap-1">
      <input v-model="minText" type="number" class="form-control form-control-sm" placeholder="最低價" aria-label="最低價" min="0" />
      <span>–</span>
      <input v-model="maxText" type="number" class="form-control form-control-sm" placeholder="最高價" aria-label="最高價" min="0" />
    </div>
    <div v-if="error" class="text-danger small mt-1" role="alert">{{ error }}</div>
  </fieldset>
</template>

<script setup>
import { computed } from 'vue'

defineProps({ error: { type: String, default: '' } })
const min = defineModel('min', { type: Number, default: null })
const max = defineModel('max', { type: Number, default: null })

/** 輸入框清空時是空字串，條件上是沒有限制（null） */
const asInput = (model) =>
  computed({
    get: () => model.value ?? '',
    set: (value) => (model.value = value === '' ? null : Number(value)),
  })
const minText = asInput(min)
const maxText = asInput(max)
</script>
