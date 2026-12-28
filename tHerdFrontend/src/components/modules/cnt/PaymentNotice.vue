<!-- 從 LINE Pay 回來時，網址會帶付款結果（?payment=…）。讀出來之後從網址拿掉，重新整理才不會再顯示一次 -->
<template>
  <div v-if="notice" class="alert alert-dismissible" :class="`alert-${notice.style}`" role="status">
    {{ notice.text }}
    <button type="button" class="btn-close" aria-label="關閉" @click="notice = null"></button>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'

const FAILED = { style: 'danger', text: '付款沒有完成，也沒有扣款，可以重新購買。' }
const NOTICES = {
  paid: { style: 'success', text: '付款完成，可以閱讀全文了。' },
  pending: { style: 'warning', text: 'LINE Pay 還在確認這筆付款，請不要重複付款。確認後會自動開放全文，請過幾分鐘再重新整理。' },
  cancelled: { style: 'secondary', text: '已經取消付款，沒有扣款。' },
  withdrawn: { style: 'warning', text: '這篇文章剛剛停止販售或改成免費了，沒有扣款。' },
  waiting: FAILED,
  failed: FAILED,
}

const route = useRoute()
const router = useRouter()
const { payment, ...query } = route.query
const notice = ref(NOTICES[payment] ?? null)
if (payment) router.replace({ query })
</script>
