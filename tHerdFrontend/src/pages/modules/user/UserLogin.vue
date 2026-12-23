<template>
  <AuthCard title="登入" intro="登入後可以查看訂單、使用優惠券與收藏商品">
    <TwoFactorForm v-if="ticket" :ticket="ticket" @success="finish" @cancel="ticket = ''" />

    <!-- 密碼正確，但信箱還沒驗證 -->
    <div v-else-if="needsEmailConfirm">
      <h2 class="h5">請先完成信箱驗證</h2>
      <p>註冊時寄了一封驗證信到 <strong>{{ email }}</strong>，按信裡的連結之後就可以登入。沒收到的話，請看看垃圾信件匣，或重新寄送。</p>
      <div v-if="confirmMail.sentTo.value" class="alert alert-success py-2">已經重新寄出，幾分鐘內會收到。</div>
      <div v-if="confirmMail.error.value" class="alert alert-danger py-2" role="alert">{{ confirmMail.error.value }}</div>
      <div class="d-grid gap-2">
        <button type="button" class="btn main-color-green" :disabled="!confirmMail.canSend.value" @click="confirmMail.send(email)">
          <span class="main-color-white-text">{{ confirmMail.buttonText('重新寄送驗證信') }}</span>
        </button>
        <button type="button" class="btn btn-link" @click="needsEmailConfirm = false">回到登入</button>
      </div>
    </div>

    <form v-else @submit.prevent="signIn">
      <div class="form-floating mb-3">
        <input
          id="login-email"
          v-model.trim="email"
          type="email"
          class="form-control"
          placeholder="you@example.com"
          autocomplete="username"
          required
          :disabled="busy"
        />
        <label for="login-email">電子郵件</label>
      </div>

      <div class="form-floating position-relative mb-3">
        <input
          id="login-password"
          v-model="password"
          :type="showPassword ? 'text' : 'password'"
          class="form-control pe-5"
          placeholder="密碼"
          autocomplete="current-password"
          required
          :disabled="busy"
        />
        <label for="login-password">密碼</label>
        <button
          type="button"
          class="btn btn-outline-secondary position-absolute top-50 end-0 translate-middle-y me-2"
          :aria-label="showPassword ? '隱藏密碼' : '顯示密碼'"
          @click="showPassword = !showPassword"
        >
          <i :class="showPassword ? 'bi bi-eye-slash' : 'bi bi-eye'"></i>
        </button>
      </div>

      <div class="form-check mb-3">
        <input id="login-remember" v-model="rememberMe" type="checkbox" class="form-check-input" :disabled="busy" />
        <label for="login-remember" class="form-check-label">保持登入</label>
        <div class="form-text mt-0">14 天內不用再登入。共用的電腦請不要勾選，關掉瀏覽器就會登出。</div>
      </div>

      <div v-if="devAccounts.length" class="mb-3">
        <span class="form-label d-block">快速輸入（測試帳號，只在本機開發出現）</span>
        <div class="d-flex flex-wrap gap-2">
          <button
            v-for="account in devAccounts"
            :key="account.email"
            type="button"
            class="btn btn-sm btn-outline-secondary"
            :disabled="busy"
            @click="fill(account)"
          >
            {{ account.label }}
          </button>
        </div>
      </div>

      <RecaptchaBox ref="recaptcha" v-model="recaptchaToken" class="mb-3" />

      <div v-if="error" class="alert alert-danger py-2" role="alert">{{ error }}</div>

      <div class="d-grid gap-2">
        <button class="btn main-color-green" :disabled="busy || !email || !password || !recaptchaToken">
          <span class="main-color-white-text">{{ busy ? '登入中…' : '登入' }}</span>
        </button>
        <router-link class="btn btn-link" :to="{ name: 'userforgot', query: email ? { email } : {} }">忘記密碼？</router-link>
      </div>

      <div class="separator text-muted my-3"><span>或</span></div>

      <button type="button" class="btn btn-outline-secondary w-100" :disabled="busy" @click="startGoogleSignIn({ back, rememberMe })">
        <i class="bi bi-google me-2"></i>用 Google 帳號登入
      </button>

      <p class="text-center mt-3 mb-0">
        還沒有帳號？<router-link :to="{ name: 'userregister' }">註冊</router-link>
      </p>
      <p class="small text-muted mt-3 mb-0">
        繼續操作代表您已經閱讀並同意我們的
        <a href="/info/terms-of-use" target="_blank">條款和條件</a>與<a href="/info/privacy" target="_blank">隱私政策</a>。
      </p>
    </form>
  </AuthCard>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AuthCard from '@/components/modules/user/AuthCard.vue'
import RecaptchaBox from '@/components/modules/user/RecaptchaBox.vue'
import TwoFactorForm from '@/components/modules/user/TwoFactorForm.vue'
import { useAuthStore } from '@/stores/auth'
import { useMailRequest } from '@/composables/useMailRequest'
import { http, errorText } from '@/api/http'
import { devAccounts } from '@/utils/devData'
import { startGoogleSignIn } from '@/utils/googleSignIn'
import { safePath } from '@/utils/safeLink'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()

const email = ref(typeof route.query.email === 'string' ? route.query.email : '')
const password = ref('')
const rememberMe = ref(true)
const showPassword = ref(false)
const recaptcha = ref(null)
const recaptchaToken = ref('')
const busy = ref(false)
const error = ref('')
const ticket = ref('')
const needsEmailConfirm = ref(false)
const confirmMail = useMailRequest('/auth/resend-confirm')

const back = computed(() => safePath(route.query.redirect))

function fill(account) {
  email.value = account.email
  password.value = account.password
  error.value = ''
}

async function signIn() {
  busy.value = true
  error.value = ''
  try {
    const { data } = await http.post('/auth/login', {
      email: email.value,
      password: password.value,
      rememberMe: rememberMe.value,
      recaptchaToken: recaptchaToken.value,
    })
    password.value = ''
    if (data.data.twoFactorTicket) ticket.value = data.data.twoFactorTicket
    else if (data.data.needsEmailConfirm) needsEmailConfirm.value = true
    else finish(data.data)
  } catch (e) {
    error.value = errorText(e, '登入失敗，請稍後再試')
    recaptcha.value?.reset()
  } finally {
    busy.value = false
  }
}

function finish(result) {
  auth.signIn(result)
}

// 剛登入成功、本來就登入了，或在別的分頁登入了，都回到原本要去的頁面
watch(
  () => auth.isAuthenticated,
  (isSignedIn) => {
    if (isSignedIn) router.replace(back.value)
  },
  { immediate: true },
)
</script>

<style scoped>
.separator {
  display: flex;
  align-items: center;
  gap: 12px;
}
.separator::before,
.separator::after {
  content: '';
  flex: 1;
  border-top: 1px solid #dee2e6;
}
</style>
