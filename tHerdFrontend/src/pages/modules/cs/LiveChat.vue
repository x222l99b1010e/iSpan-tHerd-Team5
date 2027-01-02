<!-- 和客服人員即時對話 -->
<template>
  <div class="container narrow py-5">
    <h1 class="h2 text-center mb-2 page-title">即時客服</h1>
    <p class="text-center" role="status">
      <template v-if="state === 'connected'"><i class="bi bi-circle-fill status" :class="isStaffOnline ? 'text-success' : 'text-secondary'" aria-hidden="true"></i> {{ isStaffOnline ? '客服人員在線上' : '目前沒有客服人員在線上' }}</template>
      <template v-else-if="state === 'connecting'">連線中…</template>
      <template v-else><span class="text-danger">連不上客服，10 秒後自動再試。</span><button type="button" class="btn btn-sm btn-primary ms-2" @click="connect">現在就試</button></template>
    </p>
    <div v-if="state === 'connected' && !isStaffOnline" class="alert alert-warning">
      可以先留言，客服上線後會看到。想用信箱收到回覆，請改填<router-link :to="{ name: 'TicketCreate' }">客服表單</router-link>。
    </div>

    <div ref="talk" class="talk bg-light border rounded-3 p-3" role="log" aria-live="polite" tabindex="0" aria-label="對話內容">
      <ChatBubble v-for="message in messages" :key="message.messageId" :is-mine="!message.isStaff" :time="message.createdDate">{{ message.text }}</ChatBubble>
      <p v-if="!messages.length" class="text-center text-muted mt-5">{{ state === 'connected' ? '請輸入您的問題，和訂單有關的話請附上訂單編號' : '' }}</p>
    </div>

    <form class="mt-3" @submit.prevent="submit">
      <div class="input-group">
        <textarea v-model="input" class="form-control" rows="2" :maxlength="CHAT_MESSAGE_MAX" placeholder="輸入訊息，Enter 送出、Shift+Enter 換行" aria-label="訊息" @keydown.enter="sendByEnter"></textarea>
        <button class="btn btn-primary px-4" :disabled="state !== 'connected' || sending || !input.trim()">送出</button>
      </div>
      <div v-if="sendError" class="text-danger small mt-1" role="alert">{{ sendError }}</div>
    </form>
    <p class="text-muted small mt-2">{{ auth.isAuthenticated ? '對話跟著您的帳號，下次打開還看得到，保留 180 天。' : '沒有登入時，對話只留在這個分頁，關掉就看不到了。' }}</p>
  </div>
</template>

<script setup>
import { nextTick, ref, watch } from 'vue'
import ChatBubble from '@/components/modules/cs/ChatBubble.vue'
import { useLiveChat } from '@/composables/modules/cs/useLiveChat'
import { CHAT_MESSAGE_MAX } from '@/constants/ticket'
import { useAuthStore } from '@/stores/auth'


const auth = useAuthStore()
const { messages, state, isStaffOnline, connect, send } = useLiveChat()

const talk = ref(null)
watch(
  () => messages.value.length,
  async () => {
    await nextTick()
    if (talk.value) talk.value.scrollTop = talk.value.scrollHeight
  },
)

const input = ref('')
const sending = ref(false)
const sendError = ref('')

async function submit() {
  const text = input.value.trim()
  if (!text || sending.value || state.value !== 'connected') return
  sending.value = true
  sendError.value = ''
  try {
    await send(text)
    if (input.value.trim() === text) input.value = ''
  } catch (err) {
    sendError.value = err.isExpected ? err.message : '訊息沒有送出去，請稍後再試'
  } finally {
    sending.value = false
  }
}

// 輸入法選字時按的 Enter 不送出
function sendByEnter(event) {
  if (event.shiftKey || event.isComposing) return
  event.preventDefault()
  submit()
}
</script>

<style scoped>
.narrow {
  max-width: 720px;
}
.status {
  font-size: 0.6rem;
  vertical-align: middle;
}
.talk {
  height: 400px;
  overflow-y: auto;
}
</style>
