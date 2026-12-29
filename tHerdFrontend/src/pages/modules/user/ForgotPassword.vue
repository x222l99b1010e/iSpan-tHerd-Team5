<template>
  <AuthCard title="忘記密碼" intro="輸入註冊時用的電子郵件，我們會寄一個連結讓您設定新密碼">
    <form @submit.prevent="mail.send(email)">
      <div>
        <label class="form-label" for="forgot-email">電子郵件</label>
        <input
          id="forgot-email"
          v-model.trim="email"
          type="email"
          class="form-control"
          placeholder="you@example.com"
          autocomplete="email"
          required
          :disabled="mail.busy.value"
        />
      </div>
      <div v-if="mail.sentTo.value" class="alert alert-success mt-3 mb-0">
        如果 <strong>{{ mail.sentTo.value }}</strong> 有註冊過，幾分鐘內會收到信，請按信裡的連結設定新密碼，連結一天內有效。
        沒收到的話，請看看垃圾信件匣，並確認信箱沒有打錯。一直沒收到，請填<router-link :to="{ name: 'TicketCreate' }">客服表單</router-link>。
      </div>
      <div v-if="mail.error.value" class="alert alert-danger mt-3 mb-0" role="alert">{{ mail.error.value }}</div>
      <div class="d-grid gap-2 mt-3">
        <button class="btn btn-primary" :disabled="!mail.canSend.value || !email">
          <span class="main-color-white-text">{{ mail.buttonText(mail.sentTo.value ? '再寄一次' : '寄送連結') }}</span>
        </button>
        <router-link class="btn btn-outline-secondary" :to="signIn">回到登入</router-link>
      </div>
    </form>
  </AuthCard>
</template>

<script setup>
import { ref } from 'vue'
import { useRoute } from 'vue-router'
import AuthCard from '@/components/modules/user/AuthCard.vue'
import { useMailRequest } from '@/composables/useMailRequest'
import { useSignInLinks } from '@/composables/useSignInLinks'

const route = useRoute()
const email = ref(typeof route.query.email === 'string' ? route.query.email : '')
const mail = useMailRequest('/auth/forgot')
const { signIn } = useSignInLinks()
</script>
