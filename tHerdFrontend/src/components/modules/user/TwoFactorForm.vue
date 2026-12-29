<!-- 兩步驟登入的第二步，信箱登入與 Google 登入共用 -->
<template>
  <form @submit.prevent="submit">
    <h2 class="h5">輸入驗證碼</h2>
    <p class="text-muted">
      {{ useRecovery ? '輸入啟用兩步驟驗證時保存的其中一組復原碼，每組只能用一次。' : '打開手機上的驗證器，輸入 tHerd 目前顯示的 6 位數字。' }}
    </p>
    <input
      ref="input"
      v-model.trim="code"
      class="form-control form-control-lg"
      :aria-label="useRecovery ? '復原碼' : '驗證碼'"
      :placeholder="useRecovery ? '例如 ABCDE-12345' : '000000'"
      :inputmode="useRecovery ? 'text' : 'numeric'"
      :maxlength="useRecovery ? 20 : 7"
      autocomplete="one-time-code"
      :disabled="busy"
    />
    <div v-if="error" class="alert alert-danger py-2 mt-3 mb-0" role="alert">{{ error }}</div>
    <div class="d-grid gap-2 mt-3">
      <button class="btn btn-primary" :disabled="busy || code.length < 6">
        <span class="main-color-white-text">{{ busy ? '驗證中…' : '登入' }}</span>
      </button>
      <button type="button" class="btn btn-outline-primary" :disabled="busy" @click="switchKind">
        {{ useRecovery ? '改用驗證器的 6 位數字' : '手機不在身邊？改用復原碼' }}
      </button>
      <button type="button" class="btn btn-outline-secondary" :disabled="busy" @click="emit('cancel')">回到登入</button>
    </div>
    <p class="text-muted small mt-3 mb-0">
      手機和復原碼都遺失了？請填<router-link :to="{ name: 'TicketCreate' }">客服表單</router-link>，我們確認身分後會幫您關閉兩步驟驗證。
    </p>
  </form>
</template>

<script setup>
import { nextTick, onMounted, ref } from 'vue'
import { http, errorText } from '@/api/http'

const props = defineProps({
  /** 第一步通過時後端給的代碼 */
  ticket: { type: String, required: true },
})
const emit = defineEmits(['success', 'cancel'])

const input = ref(null)
const code = ref('')
const useRecovery = ref(false)
const busy = ref(false)
const error = ref('')

async function switchKind() {
  useRecovery.value = !useRecovery.value
  code.value = ''
  error.value = ''
  await nextTick()
  input.value.focus()
}

async function submit() {
  if (busy.value || code.value.length < 6) return
  busy.value = true
  error.value = ''
  try {
    const { data } = await http.post('/auth/login-2fa', { ticket: props.ticket, code: code.value })
    emit('success', data.data)
  } catch (e) {
    error.value = errorText(e, '登入失敗，請稍後再試')
    code.value = ''
  } finally {
    busy.value = false
  }
  // 送出時欄位停用，焦點會跑掉；輸錯時移回來，可以直接再打一次
  if (!error.value) return
  await nextTick()
  input.value?.focus()
}

onMounted(() => input.value.focus())
</script>
