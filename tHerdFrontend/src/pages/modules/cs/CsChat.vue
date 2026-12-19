<template>
  <div class="chat-container center-narrow py-5">
    <h3 class="text-center main-color-green-text mb-3">智能客服</h3>

    <div class="chat-box bg-light p-3 rounded-4 shadow-sm mb-3">
      <div v-for="(m, i) in messages" :key="i" class="mb-2">
        <div v-if="m.role === 'user'" class="text-end">
          <span class="badge bg-primary text-white">{{ m.text }}</span>
        </div>

        <div v-else class="text-start">
          <div class="bg-white rounded p-2 shadow-sm" v-html="safeHtml(m.content)"></div>
        </div>
      </div>
    </div>

    <div class="input-group">
      <input v-model="input" type="text" class="form-control" maxlength="200"
             placeholder="請輸入問題..." @keyup.enter="send" />
      <button @click="send" class="btn btn-success">送出</button>
    </div>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import http from '@/api/http'
import { safeHtml } from '@/utils/safeHtml'

const input = ref('')
const messages = ref([])
const sending = ref(false)

const send = async () => {
  const msg = input.value.trim()
  if (!msg || sending.value) return
  messages.value.push({ role: 'user', text: msg })
  input.value = ''

  sending.value = true
  try {
    const { data } = await http.post('/cs/chat/ask', { message: msg })
    messages.value.push({ role: 'bot', content: data.content })
  } catch (e) {
    console.error('智能客服回覆失敗', e)
    messages.value.push({ role: 'bot', content: '客服暫時無法回應，請稍後再試，或直接聯絡客服人員。' })
  } finally {
    sending.value = false
  }
}
</script>

<style scoped>
.chat-container { max-width: 600px; }
.chat-box { max-height: 500px; overflow-y: auto; }
</style>
