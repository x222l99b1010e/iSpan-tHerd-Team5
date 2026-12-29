<!-- 重設密碼信的連結打開的頁面 -->
<template>
  <AuthCard title="設定新密碼">
    <template v-if="!link || isDone">
      <div :class="['alert', isDone ? 'alert-success' : 'alert-danger']" role="alert">
        {{ isDone ? '密碼已經改好，請用新密碼登入。其他裝置也需要重新登入。' : '這個連結不完整。請從信件裡重新按一次，或重新申請。' }}
      </div>
      <router-link class="btn btn-primary" :to="{ name: isDone ? 'userlogin' : 'userforgot' }">
        <span class="main-color-white-text">{{ isDone ? '前往登入' : '重新申請' }}</span>
      </router-link>
    </template>

    <form v-else @submit.prevent="submit">
      <div class="mb-3">
        <label class="form-label" for="reset-password">新密碼</label>
        <PasswordInput id="reset-password" v-model="password" autocomplete="new-password" required />
        <PasswordHints :value="password" />
      </div>
      <div class="mb-3">
        <label class="form-label" for="reset-confirm">再輸入一次</label>
        <PasswordInput
          id="reset-confirm"
          v-model="confirm"
          :invalid="confirm && confirm !== password ? '兩次輸入的密碼不一樣' : ''"
          autocomplete="new-password"
          required
        />
      </div>
      <div v-if="error" class="alert alert-danger" role="alert">
        {{ error }}
        <router-link :to="{ name: 'userforgot' }">重新申請連結</router-link>
      </div>
      <div class="d-grid">
        <button class="btn btn-primary" :disabled="busy || confirm !== password || Boolean(passwordError(password))">
          <span class="main-color-white-text">{{ busy ? '儲存中…' : '儲存新密碼' }}</span>
        </button>
      </div>
    </form>
  </AuthCard>
</template>

<script setup>
import { ref } from 'vue'
import AuthCard from '@/components/modules/user/AuthCard.vue'
import PasswordHints from '@/components/modules/user/PasswordHints.vue'
import PasswordInput from '@/components/modules/user/PasswordInput.vue'
import { useMailLink } from '@/composables/useMailLink'
import { useAuthStore } from '@/stores/auth'
import { http, errorText } from '@/api/http'
import { passwordError } from '@/utils/passwordRules'

const auth = useAuthStore()
const link = useMailLink()
const password = ref('')
const confirm = ref('')
const busy = ref(false)
const error = ref('')
const isDone = ref(false)

async function submit() {
  busy.value = true
  error.value = ''
  try {
    await http.post('/auth/reset-password', { ...link, newPassword: password.value })
    isDone.value = true
  } catch (e) {
    error.value = errorText(e, '密碼沒有儲存，請稍後再試')
    return
  } finally {
    busy.value = false
  }
  if (!auth.isAuthenticated) return
  try {
    // 後端已經把所有登入作廢，這個瀏覽器的也要結束，續期憑證的 cookie 一起清掉
    await auth.logout()
  } catch {
    auth.end('logout')
  }
}
</script>
