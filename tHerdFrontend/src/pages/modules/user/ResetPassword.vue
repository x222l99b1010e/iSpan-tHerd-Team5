<!-- 重設密碼信的連結打開的頁面 -->
<template>
  <AuthCard title="設定新密碼">
    <template v-if="!link || isDone">
      <div :class="['alert', isDone ? 'alert-success' : 'alert-danger']" role="alert">
        {{ isDone ? '密碼已經改好，請用新密碼登入。其他裝置也需要重新登入。' : '這個連結不完整。請從信件裡重新按一次，或重新申請。' }}
      </div>
      <router-link class="btn main-color-green" :to="{ name: isDone ? 'userlogin' : 'userforgot' }">
        <span class="main-color-white-text">{{ isDone ? '前往登入' : '重新申請' }}</span>
      </router-link>
    </template>

    <form v-else @submit.prevent="submit">
      <div class="mb-3">
        <label class="form-label" for="reset-password">新密碼</label>
        <input id="reset-password" v-model="password" type="password" class="form-control" autocomplete="new-password" maxlength="100" required />
        <PasswordHints :value="password" />
      </div>
      <div class="mb-3">
        <label class="form-label" for="reset-confirm">再輸入一次</label>
        <input id="reset-confirm" v-model="confirm" type="password" class="form-control" autocomplete="new-password" maxlength="100" required />
        <div v-if="confirm && confirm !== password" class="text-danger small mt-1">兩次輸入的密碼不一樣</div>
      </div>
      <div v-if="error" class="alert alert-danger" role="alert">
        {{ error }}
        <router-link :to="{ name: 'userforgot' }">重新申請連結</router-link>
      </div>
      <div class="d-grid">
        <button class="btn main-color-green" :disabled="busy || confirm !== password || Boolean(passwordError(password))">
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
    // 後端已經把所有登入作廢，這個瀏覽器原本有登入的話也一起結束
    if (auth.isAuthenticated) auth.end('logout')
    isDone.value = true
  } catch (e) {
    error.value = errorText(e, '密碼沒有儲存，請稍後再試')
  } finally {
    busy.value = false
  }
}
</script>
