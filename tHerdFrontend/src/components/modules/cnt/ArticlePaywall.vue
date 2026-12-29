<!-- 還沒購買的付費文章：試閱文字與購買按鈕 -->
<template>
  <div>
    <p v-if="article.preview" class="preview">{{ article.preview }}</p>
    <div class="paywall text-center p-4 mx-auto">
      <i class="bi bi-lock-fill lock"></i>
      <p class="fw-bold mb-1">這是付費文章，購買後可以閱讀全文</p>
      <p v-if="article.price > 0">
        單篇價格：<strong class="text-danger">{{ formatPrice(article.price) }}</strong>
      </p>
      <button v-if="auth.isAuthenticated" type="button" class="btn btn-primary px-4" :disabled="buying" @click="buy">
        {{ buying ? '正在前往 LINE Pay…' : '用 LINE Pay 購買' }}
      </button>
      <router-link v-else :to="{ name: 'userlogin', query: { redirect: route.fullPath } }" class="btn btn-primary px-4">登入後購買</router-link>
      <p class="small text-muted mt-3 mb-0">已經買過的話，請用當時的帳號登入。</p>
    </div>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { useRoute } from 'vue-router'
import { errorText } from '@/api/http'
import { startPurchase } from '@/api/modules/cnt/articles'
import { usePageRestored } from '@/composables/usePageRestored'
import { useAuthStore } from '@/stores/auth'
import { formatPrice } from '@/utils/productUtils'
import { error as showError } from '@/utils/sweetalert'

const props = defineProps({ article: { type: Object, required: true } })
const emit = defineEmits(['purchased'])

const auth = useAuthStore()
const route = useRoute()
const buying = ref(false)
usePageRestored(() => (buying.value = false))

async function buy() {
  buying.value = true
  try {
    const { isPaid, paymentUrl } = await startPurchase(props.article.pageId)
    if (!isPaid) {
      window.location.assign(paymentUrl)
      return
    }
    emit('purchased')
  } catch (error) {
    showError(errorText(error, '沒有連上付款服務，請稍後再試'), '沒有完成購買')
  }
  buying.value = false
}
</script>

<style scoped>
.preview {
  mask-image: linear-gradient(180deg, #000 30%, transparent);
}
.paywall {
  max-width: 520px;
  background: var(--pale);
  border-radius: var(--radius);
  border: 1px solid var(--hair);
  box-shadow: var(--shadow-soft);
}
.lock {
  font-size: 2.5rem;
  color: #f5a623;
}
</style>
