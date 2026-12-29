<template>
  <AccountLayout title="客服紀錄">
    <button type="button" class="btn btn-sm btn-primary mb-3" @click="backToList">← 回客服紀錄</button>

    <div v-if="loadError" class="alert alert-danger d-flex justify-content-between align-items-center" role="alert">
      {{ loadError }}
      <button v-if="canRetry" type="button" class="btn btn-sm btn-outline-danger" @click="load">重新載入</button>
    </div>
    <p v-else-if="!ticket" class="text-center text-muted py-5">載入中…</p>

    <template v-else>
      <div class="card p-4 mb-3">
        <div class="d-flex justify-content-between align-items-start gap-3">
          <h2 class="h5 fw-bold text-break mb-1">{{ ticket.subject }}</h2>
          <span class="badge" :class="ticketBadge(ticket.statusCode)">{{ ticket.status }}</span>
        </div>
        <small class="text-muted">表單編號 {{ ticket.ticketId }}　{{ formatDateTime(ticket.createdDate) }}　{{ ticket.categoryName }}</small>
        <a v-if="ticket.imageUrl" :href="ticket.imageUrl" target="_blank" rel="noopener noreferrer" class="mt-3"><img :src="ticket.imageUrl" alt="附上的圖片" class="attachment" /></a>
      </div>

      <div class="bg-light border rounded-3 p-3 mb-3">
        <ChatBubble v-for="message in ticket.messages" :key="message.messageId" :is-mine="!message.isStaff" :time="message.createdDate">
          <div v-if="message.isStaff" v-html="safeHtml(message.text)"></div>
          <template v-else>{{ message.text }}</template>
        </ChatBubble>
      </div>

      <form v-if="ticket.canReply" @submit.prevent="send">
        <label class="form-label fw-bold" for="ticketFollowUp">補充說明</label>
        <textarea id="ticketFollowUp" v-model="text" class="form-control" rows="4" :maxlength="MESSAGE_MAX"></textarea>
        <div v-if="sendError" class="text-danger small mt-1" role="alert">{{ sendError }}</div>
        <button class="btn btn-primary px-4 mt-2" :disabled="sending || !text.trim()">{{ sending ? '送出中…' : '送出' }}</button>
      </form>
      <p v-else class="text-muted">這筆紀錄已經結案。還有問題的話，請<router-link :to="{ name: 'TicketCreate' }">重新填一張客服表單</router-link>。</p>
    </template>
  </AccountLayout>
</template>

<script setup>
import { ref, watch } from 'vue'
import { errorText } from '@/api/http'
import { addTicketMessage, getTicket } from '@/api/modules/cs/tickets'
import AccountLayout from '@/components/account/AccountLayout.vue'
import ChatBubble from '@/components/modules/cs/ChatBubble.vue'
import { useBackToList } from '@/composables/useBackToList'
import { MESSAGE_MAX } from '@/constants/ticket'
import { formatDateTime } from '@/utils/dateFormat'
import { safeHtml } from '@/utils/safeHtml'
import { errorToast, toast } from '@/utils/sweetalert'
import { ticketBadge } from '@/utils/ticketStatus'

const props = defineProps({
  id: { type: Number, required: true },
})

const backToList = useBackToList('TicketList')

const ticket = ref(null)
const loadError = ref('')
const canRetry = ref(false)
async function load() {
  const { id } = props
  loadError.value = ''
  try {
    const data = await getTicket(id)
    if (id === props.id) ticket.value = data
  } catch (err) {
    if (id !== props.id) return
    // 送出補充說明後的重讀失敗時，原本的內容留著
    if (ticket.value) return errorToast('已經送出，但是畫面沒有更新，請重新整理')
    loadError.value = errorText(err, '客服紀錄讀取失敗，請稍後再試')
    canRetry.value = err.response?.status !== 404
  }
}
watch(
  () => props.id,
  () => {
    ticket.value = null
    load()
  },
  { immediate: true },
)

const text = ref('')
const sending = ref(false)
const sendError = ref('')
async function send() {
  if (sending.value) return
  sending.value = true
  sendError.value = ''
  try {
    await addTicketMessage(props.id, text.value)
    text.value = ''
    toast('已經送出，客服會再回覆您')
    await load()
  } catch (err) {
    sendError.value = errorText(err, '沒有送出去，請稍後再試')
  } finally {
    sending.value = false
  }
}
</script>

<style scoped>
.attachment {
  max-width: 200px;
  max-height: 160px;
  border-radius: var(--radius);
}
</style>
