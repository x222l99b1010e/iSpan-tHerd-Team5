<!-- 一則常見問題：點標題展開答案，答案下方可以回報有沒有幫助 -->
<template>
  <div class="faq-item">
    <button type="button" class="title main-color-green-text fw-semibold" :aria-expanded="open" :aria-controls="`${id}-answer`" @click="emit('toggle')">
      <span>{{ faq.title }}<small v-if="showCategory" class="d-block fw-normal text-muted">{{ faq.categoryName }}</small></span>
      <i class="bi" :class="open ? 'bi-chevron-up' : 'bi-chevron-down'" aria-hidden="true"></i>
    </button>
    <div v-if="open" :id="`${id}-answer`" class="answer">
      <div class="text-secondary" v-html="answer"></div>
      <div class="d-flex flex-wrap align-items-center gap-2 mt-3 pt-3 border-top small" role="status">
        <span v-if="sent">{{ sent }}</span>
        <template v-else>
          <span class="text-muted">這則說明有幫助嗎？</span>
          <button type="button" class="btn btn-sm btn-outline-primary" :disabled="sending" @click="send(true)"><i class="bi bi-hand-thumbs-up me-1"></i>有</button>
          <button type="button" class="btn btn-sm btn-outline-secondary" :disabled="sending" @click="send(false)"><i class="bi bi-hand-thumbs-down me-1"></i>沒有</button>
          <span v-if="failText" class="text-danger">{{ failText }}</span>
        </template>
      </div>
    </div>
  </div>
</template>

<script setup>
import { computed, ref, useId } from 'vue'
import { errorText } from '@/api/http'
import { sendFaqFeedback } from '@/api/modules/cs/faqs'
import { safeHtml } from '@/utils/safeHtml'

const props = defineProps({
  faq: { type: Object, required: true },
  open: { type: Boolean, default: false },
  showCategory: { type: Boolean, default: false },
})
const emit = defineEmits(['toggle'])

const id = useId()
const answer = computed(() => safeHtml(props.faq.answerHtml))

const sending = ref(false)
const sent = ref('')
const failText = ref('')

async function send(isHelpful) {
  sending.value = true
  failText.value = ''
  try {
    await sendFaqFeedback(props.faq.faqId, isHelpful)
    sent.value = isHelpful ? '謝謝您的回饋！' : '謝謝您的回饋，我們會再補充說明。'
  } catch (err) {
    failText.value = errorText(err, '沒有送出去，請稍後再試')
  } finally {
    sending.value = false
  }
}
</script>

<style scoped>
.faq-item + .faq-item {
  border-top: 1px solid var(--hair);
}
.title {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 1rem;
  width: 100%;
  padding: 0.75rem 0;
  text-align: left;
  background: none;
  border: 0;
}
.title .bi {
  display: grid;
  flex: 0 0 auto;
  place-items: center;
  width: 28px;
  height: 28px;
  color: #fff;
  background: var(--main-color);
  border-radius: var(--radius-sm);
}
.title:hover span {
  text-decoration: underline;
}
.answer {
  padding: 1rem;
  margin-bottom: 0.75rem;
  overflow-wrap: anywhere;
  background: var(--pale);
  border: 1px solid var(--hair);
  border-radius: var(--radius);
}
</style>
