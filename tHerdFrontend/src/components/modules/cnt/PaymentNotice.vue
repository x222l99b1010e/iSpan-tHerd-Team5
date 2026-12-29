<!-- 從 LINE Pay 回來時，網址會帶付款結果（?payment=…）。讀出來之後從網址拿掉，重新整理才不會再顯示一次 -->
<template>
  <div v-if="notice" class="alert alert-dismissible" :class="`alert-${notice.style}`" role="status">
    {{ notice.text }}
    <router-link v-if="needsSignIn" :to="signIn" class="btn btn-sm btn-primary ms-2">登入</router-link>
    <button type="button" class="btn-close" aria-label="關閉" @click="closed = true"></button>
  </div>
</template>

<script setup>
import { computed, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useSignInLinks } from '@/composables/useSignInLinks'
import { useAuthStore } from '@/stores/auth'

const FAILED = { style: 'danger', text: '付款沒有完成，也沒有扣款，可以重新購買。' }
const NOTICES = {
  paid: { style: 'success', text: '付款完成，可以閱讀全文了。' },
  pending: { style: 'warning', text: 'LINE Pay 還在確認這筆付款，請不要重複付款。確認後會自動開放全文，請過幾分鐘再重新整理。' },
  cancelled: { style: 'secondary', text: '已經取消付款，沒有扣款。' },
  withdrawn: { style: 'warning', text: '這篇文章剛剛停止販售或改成免費了，沒有扣款。' },
  waiting: FAILED,
  failed: FAILED,
}

const auth = useAuthStore()
const route = useRoute()
const { signIn } = useSignInLinks()
const router = useRouter()
const { payment, ...query } = route.query
const closed = ref(false)
/** 付款 App 可能用另一個瀏覽器開回網站，那裡沒有登入 */
const needsSignIn = computed(() => payment === 'paid' && !auth.isAuthenticated)
const notice = computed(() => {
  if (closed.value) return null
  return needsSignIn.value ? { style: 'success', text: '付款完成。請用購買時的帳號登入，就可以閱讀全文。' } : NOTICES[payment]
})
if (payment) router.replace({ query })
</script>
