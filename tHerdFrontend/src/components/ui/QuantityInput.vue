<!-- 數量：加減按鈕與可以直接輸入的數字框，超出範圍時改成最接近的數字 -->
<template>
  <div class="quantity-box">
    <button type="button" aria-label="減少一件" :disabled="disabled || model <= min" @click="set(model - 1)"><i class="bi bi-dash"></i></button>
    <input :id="id" type="number" :min="min" :max="max" :value="model" :disabled="disabled" :aria-label="label" @change="set($event.target.value, $event.target)" />
    <button type="button" aria-label="增加一件" :disabled="disabled || model >= max" @click="set(model + 1)"><i class="bi bi-plus"></i></button>
  </div>
</template>

<script setup>
import { nextTick } from 'vue'

const props = defineProps({
  id: { type: String, default: undefined },
  label: { type: String, default: undefined },
  min: { type: Number, default: 1 },
  max: { type: Number, required: true },
  disabled: { type: Boolean, default: false },
})
const model = defineModel({ type: Number, required: true })

async function set(value, input) {
  const number = Math.trunc(Number(value))
  if (String(value).trim() !== '' && Number.isFinite(number)) model.value = Math.max(props.min, Math.min(number, props.max))
  // 改成範圍內的數字，或外面沒有接受時，數字框要改回目前的數量
  await nextTick()
  if (input) input.value = model.value
}
</script>

<style scoped>
.quantity-box {
  display: flex;
  overflow: hidden;
  border: 1px solid var(--field-line);
  border-radius: var(--radius-sm);
}
button {
  flex: 0 0 auto;
  width: 48px;
  height: 48px;
  font-size: 1.4rem;
  color: #fff;
  background: var(--main-color);
  border: none;
}
button:hover:not(:disabled) {
  background: var(--main-color-dark);
}
button:disabled {
  cursor: not-allowed;
  background: #b9cbcf;
}
input {
  flex: 1;
  min-width: 0;
  font-size: 1.1rem;
  font-weight: 600;
  text-align: center;
  appearance: textfield;
  background: #fff;
  border: none;
}
input::-webkit-outer-spin-button,
input::-webkit-inner-spin-button {
  margin: 0;
  appearance: none;
}
</style>
