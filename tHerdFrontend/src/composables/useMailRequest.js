import { computed, onUnmounted, reactive, ref } from 'vue'
import { http, errorText } from '@/api/http'

const COOLDOWN = 60_000

/**
 * 請後端寄信（驗證信、重設密碼）。同一個信箱的同一種信一分鐘只寄一封，寄過之後按鈕倒數完才能再按；換了信箱可以馬上寄
 * @param {string} url 後端端點，收 { email }
 * @param {import('vue').Ref<string>} email 要寄到哪個信箱
 */
export function useMailRequest(url, email) {
  const busy = ref(false)
  const error = ref('')
  const sentTo = ref('')
  const readyAt = reactive(new Map())
  const now = ref(0)
  let timer = null

  const secondsLeft = computed(() => Math.max(0, Math.ceil(((readyAt.get(email.value.toLowerCase()) ?? 0) - now.value) / 1000)))

  function startCooldown() {
    now.value = Date.now()
    readyAt.set(email.value.toLowerCase(), now.value + COOLDOWN)
    clearInterval(timer)
    timer = setInterval(() => {
      now.value = Date.now()
      if (now.value >= Math.max(...readyAt.values())) clearInterval(timer)
    }, 1000)
  }

  async function send() {
    if (busy.value) return
    busy.value = true
    error.value = ''
    sentTo.value = ''
    try {
      await http.post(url, { email: email.value })
      sentTo.value = email.value
      startCooldown()
    } catch (e) {
      error.value = errorText(e, '信件沒有寄出，請稍後再試')
    } finally {
      busy.value = false
    }
  }

  onUnmounted(() => clearInterval(timer))

  const canSend = computed(() => !busy.value && secondsLeft.value <= 0)
  const buttonText = (text) => (busy.value ? '寄送中…' : secondsLeft.value > 0 ? `${text}（${secondsLeft.value} 秒後）` : text)

  return { busy, error, sentTo, canSend, buttonText, startCooldown, send }
}
