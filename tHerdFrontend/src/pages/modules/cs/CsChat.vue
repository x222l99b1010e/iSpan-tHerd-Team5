<!-- 智能客服：用一句話問，回答相關的常見問題 -->
<template>
  <div class="container narrow py-5">
    <h1 class="h2 text-center mb-2 main-color-green-text">智能客服</h1>
    <p class="text-center text-muted">用一句話問，從常見問題裡找答案。這裡是自動回覆，不是真人。</p>

    <div ref="talk" class="talk bg-light rounded-4 shadow-sm p-3 mb-3" role="log" aria-live="polite">
      <div v-for="message in messages" :key="message.id" class="mb-3" :class="{ 'text-end': message.isMine }">
        <div class="bubble" :class="message.isMine ? 'is-mine' : 'bg-white shadow-sm'">
          <p class="mb-0">{{ message.text }}</p>
          <div v-if="message.faqs?.length" class="mt-2">
            <FaqItem v-for="faq in message.faqs" :key="faq.faqId" :faq="faq" show-category :open="message.openId === faq.faqId" @toggle="message.openId = message.openId === faq.faqId ? null : faq.faqId" />
          </div>
          <ContactOptions v-if="message.showContact" class="mt-1" except="CsChat" />
        </div>
      </div>
      <p v-if="sending" class="text-muted small mb-0">正在找答案…</p>
    </div>

    <form class="input-group" @submit.prevent="send">
      <input v-model="input" type="text" class="form-control" maxlength="200" placeholder="輸入想問的事，例如「怎麼取消訂單」" aria-label="想問的事" />
      <button class="btn btn-primary px-4" :disabled="sending || !input.trim()">送出</button>
    </form>
  </div>
</template>

<script setup>
import { nextTick, ref } from 'vue'
import { errorText } from '@/api/http'
import { askFaq } from '@/api/modules/cs/faqs'
import ContactOptions from '@/components/modules/cs/ContactOptions.vue'
import FaqItem from '@/components/modules/cs/FaqItem.vue'

const talk = ref(null)
const input = ref('')
const sending = ref(false)
const messages = ref([{ id: 0, text: '您好！想問什麼呢？例如「運費多少」「退款需要多久」。' }])

async function add(message) {
  messages.value.push({ id: messages.value.length, ...message })
  await nextTick()
  talk.value?.lastElementChild?.scrollIntoView({ block: 'nearest' })
}

async function send() {
  const text = input.value.trim()
  if (!text || sending.value) return
  input.value = ''
  sending.value = true
  add({ text, isMine: true })
  try {
    const { faqs, ...reply } = await askFaq(text)
    // 只有一則時直接打開
    await add({ ...reply, faqs, openId: faqs.length === 1 ? faqs[0].faqId : null })
  } catch (err) {
    await add({ text: errorText(err, '現在沒辦法回答，請稍後再試，或直接找客服人員。'), showContact: true })
  } finally {
    sending.value = false
  }
}
</script>

<style scoped>
.narrow {
  max-width: 720px;
}
.talk {
  min-height: 240px;
}
.bubble {
  display: inline-block;
  max-width: 100%;
  padding: 0.75rem 1rem;
  overflow-wrap: anywhere;
  text-align: left;
  border-radius: 1rem;
}
.is-mine {
  max-width: 85%;
  color: #fff;
  background: var(--main-color);
}
</style>
