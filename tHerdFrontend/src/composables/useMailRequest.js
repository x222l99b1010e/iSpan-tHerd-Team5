import { computed, onUnmounted, ref } from 'vue'
import { http, errorText } from '@/api/http'

const COOLDOWN_SECONDS = 60

/**
 * 請後端寄信（驗證信、重設密碼）。同一種信一分鐘只寄一封，寄過之後按鈕倒數完才能再按
 * @param {string} url 後端端點，收 { email }
 */
export function useMailRequest(url) {
  const busy = ref(false)
  const error = ref('')
  const sentTo = ref('')
  const secondsLeft = ref(0)
  let timer = null

  function startCooldown() {
    clearInterval(timer)
    secondsLeft.value = COOLDOWN_SECONDS
    timer = setInterval(() => {
      if (--secondsLeft.value <= 0) clearInterval(timer)
    }, 1000)
  }

  async function send(email) {
    if (busy.value) return
    busy.value = true
    error.value = ''
    try {
      await http.post(url, { email })
      sentTo.value = email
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
