<!-- 密碼欄位，右邊的按鈕可以顯示輸入的內容。autocomplete、required 這些屬性直接寫在元件上，會放到輸入框 -->
<template>
  <div class="input-group" :class="{ 'has-validation': invalid }">
    <input v-model="value" :id="id" :type="visible ? 'text' : 'password'" class="form-control" maxlength="100" v-bind="{ ...$attrs, ...errorAttrs(id, invalid) }" />
    <button type="button" class="btn btn-outline-secondary" :aria-label="visible ? '隱藏密碼' : '顯示密碼'" :aria-pressed="visible" @click="visible = !visible">
      <i class="bi" :class="visible ? 'bi-eye-slash' : 'bi-eye'"></i>
    </button>
    <div v-if="invalid" :id="`${id}-error`" class="invalid-feedback">{{ invalid }}</div>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { errorAttrs } from '@/utils/fieldError'

defineOptions({ inheritAttrs: false })
const value = defineModel({ type: String, required: true })
defineProps({
  id: { type: String, required: true },
  /** 錯誤說明，沒有錯誤時留空 */
  invalid: { type: String, default: '' },
})

const visible = ref(false)
</script>
