<!-- 從 Google 登入回來 -->
<template>
  <AuthCard title="Google 登入">
    <TwoFactorForm v-if="ticket" :ticket="ticket" @success="finish" @cancel="backToSignIn" />
    <template v-else-if="error">
      <div class="alert alert-danger" role="alert">{{ error }}</div>
      <button type="button" class="btn main-color-green" @click="backToSignIn">
        <span class="main-color-white-text">回到登入</span>
      </button>
    </template>
    <p v-else class="text-center text-muted mb-0">正在登入，請稍候…</p>
  </AuthCard>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AuthCard from '@/components/modules/user/AuthCard.vue'
import TwoFactorForm from '@/components/modules/user/TwoFactorForm.vue'
import { useAuthStore } from '@/stores/auth'
import { http, errorText } from '@/api/http'
import { isMyGoogleSignIn } from '@/utils/googleSignIn'
import { safePath } from '@/utils/safeLink'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()

// 代碼用一次就失效，先記下來再從網址拿掉，按上一頁或重新整理才不會又送一次
const { code, state, error: failure, redirect } = route.query
const back = safePath(redirect)
const ticket = ref('')
const error = ref('')

function finish(result) {
  auth.signIn(result)
  router.replace(back)
}

function backToSignIn() {
  router.replace({ name: 'userlogin', query: { redirect: back } })
}

onMounted(async () => {
  window.history.replaceState(window.history.state, '', route.path)
  if (!isMyGoogleSignIn(state)) {
    error.value = '這次登入不是從這個瀏覽器開始的，或已經用過了，請重新登入'
    return
  }
  if (failure || !code) {
    error.value = failure || 'Google 登入沒有完成，請再試一次'
    return
  }
  try {
    const { data } = await http.post('/auth/external/exchange', { code })
    if (data.data.twoFactorTicket) ticket.value = data.data.twoFactorTicket
    else finish(data.data)
  } catch (e) {
    error.value = errorText(e, 'Google 登入沒有完成，請再試一次')
  }
})
</script>
