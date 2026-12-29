<!-- Google reCAPTCHA v2 勾選框。v-model 是驗證結果，過期或重設時變回空字串 -->
<template>
  <div>
    <div ref="box"></div>
    <div v-if="error" class="text-danger small mt-2" role="alert">{{ error }}</div>
  </div>
</template>

<script setup>
import { onBeforeUnmount, onMounted, ref } from 'vue'

const token = defineModel({ type: String, default: '' })

const READY_CALLBACK = 'onRecaptchaApiLoaded'
const SCRIPT_URL = `https://www.recaptcha.net/recaptcha/api.js?onload=${READY_CALLBACK}&render=explicit`
const LOAD_ERROR = '人機驗證沒有載入，請重新整理頁面，或檢查網路與擋廣告的擴充功能'

const siteKey = document.querySelector('meta[name="recaptcha-site-key"]')?.content
const box = ref(null)
const error = ref('')
let widgetId = null
let isUnmounted = false

function load() {
  return new Promise((resolve, reject) => {
    if (window.grecaptcha?.render) return resolve()
    window[READY_CALLBACK] = resolve
    // 前一次進這一頁時加的還在載入，等它呼叫 READY_CALLBACK 就好
    if (document.querySelector(`script[src="${SCRIPT_URL}"]`)) return
    const script = document.createElement('script')
    script.src = SCRIPT_URL
    script.async = true
    script.onerror = () => {
      script.remove()
      reject(new Error(LOAD_ERROR))
    }
    document.head.appendChild(script)
  })
}

function reset() {
  token.value = ''
  if (widgetId !== null) window.grecaptcha.reset(widgetId)
}

onMounted(async () => {
  try {
    if (!siteKey) throw new Error(LOAD_ERROR)
    await load()
    if (isUnmounted) return
    widgetId = window.grecaptcha.render(box.value, {
      sitekey: siteKey,
      callback: (value) => {
        token.value = value
        error.value = ''
      },
      'expired-callback': () => {
        token.value = ''
        error.value = '驗證已經過期，請重新勾選「我不是機器人」'
      },
      'error-callback': () => {
        token.value = ''
        error.value = LOAD_ERROR
      },
    })
  } catch {
    error.value = LOAD_ERROR
  }
})

// 驗證結果只能用一次，離開時清掉，回來時才不會拿舊的送出
onBeforeUnmount(() => {
  isUnmounted = true
  token.value = ''
})

defineExpose({ reset })
</script>
