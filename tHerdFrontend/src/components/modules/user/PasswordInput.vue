<!-- 密碼欄位，右邊的按鈕可以顯示輸入的內容。id、maxlength 這些屬性直接寫在元件上 -->
<template>
  <div class="input-group" :class="{ 'has-validation': invalid }">
    <input v-model="value" v-bind="$attrs" :type="visible ? 'text' : 'password'" class="form-control" :class="{ 'is-invalid': invalid }" maxlength="100" />
    <button type="button" class="btn btn-outline-secondary" :aria-label="visible ? '隱藏密碼' : '顯示密碼'" :aria-pressed="visible" @click="visible = !visible">
      <i class="bi" :class="visible ? 'bi-eye-slash' : 'bi-eye'"></i>
    </button>
    <div v-if="invalid" class="invalid-feedback">{{ invalid }}</div>
  </div>
</template>

<script setup>
import { ref } from 'vue'

defineOptions({ inheritAttrs: false })
const value = defineModel({ type: String, required: true })
defineProps({
  /** 錯誤說明，沒有錯誤時留空 */
  invalid: { type: String, default: '' },
})

const visible = ref(false)
</script>
