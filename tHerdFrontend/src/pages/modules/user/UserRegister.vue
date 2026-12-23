<template>
  <div class="register-page">
    <!-- 頁首 Hero -->
    <header class="hero">
      <div class="hero-inner">
        <h1 class="hero-title">建立帳戶</h1>
        <p class="hero-subtitle">
          輕鬆管理訂單、快速結帳、取得專屬優惠。已經有帳戶了嗎？
          <router-link :to="{ name: 'userlogin' }">前往登入</router-link>
        </p>
      </div>
    </header>

    <div class="container">
      <div class="grid">
        <section v-if="isSent" class="card form-card">
          <h2 class="form-title">還差一步：請到信箱收信</h2>
          <p>我們寄了一封信到 <strong>{{ email }}</strong>，請按信裡的連結完成註冊。沒收到的話，請看看垃圾信件匣，並確認信箱沒有打錯。</p>
          <div v-if="confirmMail.sentTo.value" class="alert alert-success">已經重新寄出，幾分鐘內會收到。</div>
          <div v-if="confirmMail.error.value" class="alert alert-danger" role="alert">{{ confirmMail.error.value }}</div>
          <div class="actions">
            <button type="button" class="btn btn-primary" @click="goToSignIn">前往登入</button>
            <button type="button" class="btn btn-outline" :disabled="!confirmMail.canSend.value" @click="confirmMail.send(email)">
              {{ confirmMail.buttonText('重新寄送驗證信') }}
            </button>
            <button type="button" class="btn btn-ghost" @click="isSent = false">信箱打錯了，回去修改</button>
          </div>
        </section>

        <section v-else class="card form-card">
          <h2 class="form-title">註冊帳戶</h2>
          <p class="form-subtitle">請填寫以下資料，有 <span class="req">*</span> 的必填。</p>

          <form class="form-body" novalidate @submit.prevent="register">
            <div class="row row-2">
              <div class="field">
                <label class="label" for="reg-last-name">姓氏 <span class="req">*</span></label>
                <input
                  id="reg-last-name"
                  v-model.trim="lastName"
                  class="input"
                  maxlength="20"
                  autocomplete="family-name"
                  :class="{ 'is-invalid': touched.lastName && lastNameError }"
                  @blur="touch('lastName')"
                />
                <div v-if="touched.lastName && lastNameError" class="field-error">{{ lastNameError }}</div>
              </div>
              <div class="field">
                <label class="label" for="reg-first-name">名字 <span class="req">*</span></label>
                <input
                  id="reg-first-name"
                  v-model.trim="firstName"
                  class="input"
                  maxlength="20"
                  autocomplete="given-name"
                  :class="{ 'is-invalid': touched.firstName && firstNameError }"
                  @blur="touch('firstName')"
                />
                <div v-if="touched.firstName && firstNameError" class="field-error">{{ firstNameError }}</div>
              </div>
            </div>

            <div class="row">
              <div class="field">
                <label class="label" for="reg-email">Email <span class="req">*</span></label>
                <input
                  id="reg-email"
                  v-model.trim="email"
                  type="email"
                  class="input"
                  placeholder="you@example.com"
                  maxlength="256"
                  autocomplete="email"
                  :class="{ 'is-invalid': touched.email && emailError }"
                  @blur="touch('email')"
                />
                <div v-if="touched.email && emailError" class="field-error">{{ emailError }}</div>
              </div>
            </div>

            <div class="row">
              <div class="field">
                <label class="label" for="reg-password">密碼 <span class="req">*</span></label>
                <input
                  id="reg-password"
                  v-model="password"
                  type="password"
                  class="input"
                  maxlength="100"
                  autocomplete="new-password"
                  :class="{ 'is-invalid': touched.password && passwordMessage }"
                  @blur="touch('password')"
                />
                <div v-if="touched.password && passwordMessage" class="field-error">{{ passwordMessage }}</div>
                <PasswordHints :value="password" />
              </div>
            </div>

            <div class="row row-2">
              <div class="field">
                <label class="label" for="reg-phone">手機號碼 <span class="req">*</span></label>
                <input
                  id="reg-phone"
                  v-model.trim="phoneNumber"
                  class="input"
                  placeholder="0900000000"
                  maxlength="10"
                  inputmode="numeric"
                  autocomplete="tel-national"
                  :class="{ 'is-invalid': touched.phoneNumber && phoneError }"
                  @blur="touch('phoneNumber')"
                />
                <div v-if="touched.phoneNumber && phoneError" class="field-error">{{ phoneError }}</div>
              </div>
              <div class="field">
                <label class="label" for="reg-referral">推薦碼（沒有請留空）</label>
                <input id="reg-referral" v-model.trim="usedReferralCode" class="input" maxlength="20" placeholder="例如 REF-1A2B3C4D" />
              </div>
            </div>

            <div class="row">
              <fieldset class="field">
                <legend class="label">性別 <span class="req">*</span></legend>
                <div class="segmented">
                  <template v-for="option in GENDERS" :key="option">
                    <input :id="`reg-gender-${option}`" v-model="gender" type="radio" class="segmented-input" name="gender" :value="option" />
                    <label class="segmented-btn" :for="`reg-gender-${option}`">{{ option }}</label>
                  </template>
                </div>
                <div v-if="touched.gender && genderError" class="field-error">{{ genderError }}</div>
              </fieldset>
            </div>

            <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
            <div class="actions">
              <button class="btn btn-primary" :disabled="busy">{{ busy ? '送出中…' : '註冊' }}</button>
              <router-link class="btn btn-ghost" :to="{ name: 'userlogin' }">已有帳號？去登入</router-link>
              <button v-if="devRegistration" type="button" class="btn btn-outline" :disabled="busy" @click="fillTestData">
                填入測試資料（只在本機開發出現）
              </button>
            </div>

            <div class="footnote">
              按「註冊」代表您同意我們的
              <a href="/info/terms-of-use" target="_blank">條款和條件</a>與<a href="/info/privacy" target="_blank">隱私政策</a>。
            </div>
          </form>
        </section>

        <!-- 右：品牌/安心購買/為什麼選擇我們（靜態資訊） -->
        <aside class="card promo-card">
          <h3 class="promo-title">為什麼選擇我們</h3>
          <ul class="promo-list">
            <li>嚴選正貨｜廠商直送</li>
            <li>會員專屬｜生日禮金</li>
            <li>快速結帳｜多元支付</li>
            <li>訂單追蹤｜即時客服</li>
          </ul>
          <div class="promo-badge">
            <div class="stars" aria-label="5 星評價">★★★★★</div>
            <div class="badge-text">超過 100,000 則好評</div>
          </div>
        </aside>
      </div>
    </div>
  </div>
</template>

<script setup>
import { computed, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import PasswordHints from '@/components/modules/user/PasswordHints.vue'
import { useMailRequest } from '@/composables/useMailRequest'
import { http, errorText } from '@/api/http'
import { devRegistration } from '@/utils/devData'
import { passwordError } from '@/utils/passwordRules'

const GENDERS = ['男', '女', '不透露']

const router = useRouter()

const email = ref('')
const password = ref('')
const lastName = ref('')
const firstName = ref('')
const phoneNumber = ref('')
const gender = ref('')
const usedReferralCode = ref('')

const busy = ref(false)
const error = ref('')
const isSent = ref(false)
const confirmMail = useMailRequest('/auth/resend-confirm')

// 離開欄位之後才顯示那一欄的錯誤；按註冊時全部顯示
const touched = reactive({ lastName: false, firstName: false, email: false, password: false, phoneNumber: false, gender: false })
const touch = (field) => {
  touched[field] = true
}

const lastNameError = computed(() => (lastName.value ? '' : '請輸入姓氏'))
const firstNameError = computed(() => (firstName.value ? '' : '請輸入名字'))
const emailError = computed(() => {
  if (!email.value) return '請輸入 Email'
  return /^\S+@\S+\.\S+$/.test(email.value) ? '' : 'Email 格式不正確'
})
const passwordMessage = computed(() => passwordError(password.value))
const phoneError = computed(() => {
  if (!phoneNumber.value) return '請輸入手機號碼'
  return /^09\d{8}$/.test(phoneNumber.value) ? '' : '手機號碼格式不正確（例：0900000000）'
})
const genderError = computed(() => (gender.value ? '' : '請選擇性別'))

const isValid = computed(() =>
  [lastNameError, firstNameError, emailError, passwordMessage, phoneError, genderError].every((message) => !message.value),
)

async function register() {
  Object.keys(touched).forEach(touch)
  error.value = ''
  if (!isValid.value) {
    error.value = '有欄位還沒填好，請看紅字的說明'
    return
  }
  busy.value = true
  try {
    await http.post('/auth/register', {
      email: email.value,
      password: password.value,
      lastName: lastName.value,
      firstName: firstName.value,
      phoneNumber: phoneNumber.value,
      gender: gender.value,
      usedReferralCode: usedReferralCode.value,
    })
    isSent.value = true
    confirmMail.startCooldown()
    window.scrollTo({ top: 0 })
  } catch (e) {
    error.value = errorText(e, '註冊沒有完成，請稍後再試')
  } finally {
    busy.value = false
  }
}

function fillTestData() {
  lastName.value = devRegistration.lastName ?? ''
  firstName.value = devRegistration.firstName ?? ''
  email.value = devRegistration.email ?? ''
  password.value = devRegistration.password ?? ''
  phoneNumber.value = devRegistration.phoneNumber ?? ''
  usedReferralCode.value = devRegistration.usedReferralCode ?? ''
  gender.value = gender.value || '男'
}

const goToSignIn = () => router.replace({ name: 'userlogin', query: { email: email.value } })
</script>

<style scoped>
/* ====== 佈局 ====== */
.register-page { background: #fafafa; min-height: 100vh; }
.container { max-width: 1100px; margin: 0 auto; padding: 16px; }
.grid {
  display: grid;
  grid-template-columns: 1.3fr 0.7fr;
  gap: 20px;
}
@media (max-width: 992px) {
  .grid { grid-template-columns: 1fr; }
}

/* ====== Hero ====== */
.hero {
  background: linear-gradient(180deg, #f0f7f4, #ffffff 60%);
  border-bottom: 1px solid #eef2f3;
}
.hero-inner { max-width: 1100px; margin: 0 auto; padding: 28px 16px 8px; }
.hero-title { font-size: 28px; font-weight: 800; margin: 0 0 4px; color: #1f2937; }
.hero-subtitle { color: #6b7280; margin: 0; }
.hero-subtitle a { color: #0d9488; text-decoration: none; }
.hero-subtitle a:hover { text-decoration: underline; }

/* ====== 卡片 ====== */
.card {
  background: #fff; border: 1px solid #e5e7eb; border-radius: 16px;
  box-shadow: 0 2px 10px rgba(0,0,0,0.03);
}
.form-card { padding: 18px 18px 20px; }
.promo-card { padding: 18px; }

/* ====== 表單 ====== */
.form-title { font-size: 20px; font-weight: 700; margin: 4px 0 2px; color: #111827; }
.form-subtitle { color: #6b7280; margin-bottom: 12px; }

.form-body { margin-top: 8px; }

.row { display: grid; gap: 12px; margin-bottom: 14px; }
.row-2 { grid-template-columns: 1fr 1fr; }
@media (max-width: 640px) { .row-2 { grid-template-columns: 1fr; } }

legend.label { float: none; width: auto; font-size: inherit; }
.label { display: inline-block; font-weight: 700; margin-bottom: 6px; color: #374151; }
.req { color: #ef4444; margin-left: 2px; }

.input {
  width: 100%; border: 1px solid #d1d5db; border-radius: 10px;
  padding: 10px 12px; font-size: 14px; transition: border-color .12s, box-shadow .12s;
}
.input:focus {
  outline: none; border-color: #0ea5e9; box-shadow: 0 0 0 3px rgba(14,165,233,.15);
}

/* 分段按鈕（性別） */
.segmented { display: inline-flex; background: #f3f4f6; border-radius: 12px; padding: 4px; gap: 4px; }
.segmented-input { position: absolute; opacity: 0; pointer-events: none; }
.segmented-btn {
  padding: 8px 14px; border-radius: 10px; background: transparent; border: 1px solid transparent;
  cursor: pointer; user-select: none; font-size: 14px; color: #374151;
}
.segmented-input:checked + .segmented-btn {
  background: #111827; color: #fff; border-color: #111827;
}
.segmented-btn:hover { background: #e5e7eb; }

/* 訊息 */
.alert {
  border-radius: 10px; padding: 10px 12px; font-size: 14px; margin-top: 4px;
}
.alert-success { background: #ecfdf5; color: #065f46; border: 1px solid #a7f3d0; }
.alert-danger  { background: #fef2f2; color: #991b1b; border: 1px solid #fecaca; }
.alert-info    { background: #eff6ff; color: #1e3a8a; border: 1px solid #bfdbfe; }

/* 動作 */
.actions { display: flex; flex-wrap: wrap; gap: 10px; margin-top: 6px; }
.btn {
  border-radius: 999px; padding: 10px 16px; font-weight: 700; font-size: 14px;
  border: 1px solid transparent; cursor: pointer; transition: transform .08s ease, box-shadow .12s;
}
.btn:active { transform: translateY(1px); }
.btn-primary { background: #0ea5e9; color: #fff; }
.btn-primary:disabled { opacity: .7; cursor: not-allowed; }
.btn-success { background: #10b981; color: #fff; }
.btn-outline { background: #fff; color: #374151; border-color: #d1d5db; }
.btn-ghost { background: transparent; color: #374151; border-color: #e5e7eb; }
.btn:hover { box-shadow: 0 4px 12px rgba(0,0,0,.08); }

/* footnote */
.footnote {
  margin-top: 10px; color: #6b7280; font-size: 12px;
}
.footnote a { color: #0d9488; text-decoration: none; }
.footnote a:hover { text-decoration: underline; }

/* 右側推廣 */
.promo-title { font-size: 18px; font-weight: 800; margin: 0 0 8px; color: #111827; }
.promo-list { margin: 12px 0 14px 18px; color: #374151; }
.promo-badge { background: #f9fafb; border: 1px solid #e5e7eb; border-radius: 12px; padding: 14px; text-align: center; }
.stars { letter-spacing: 2px; font-size: 18px; color: #f59e0b; }
.badge-text { font-size: 12px; color: #6b7280; margin-top: 6px; }

.is-invalid {
  border-color: #ef4444 !important;
  box-shadow: 0 0 0 3px rgba(239, 68, 68, .12);
}
.field-error {
  color: #b91c1c;
  font-size: 12px;
  margin-top: 6px;
}
</style>
