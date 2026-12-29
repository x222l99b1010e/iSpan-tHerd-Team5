<template>
  <div class="container register-page py-4">
    <div class="text-center mb-3">
      <router-link :to="{ name: 'home' }">
        <img src="/homePageIcon/tHerd-header.png" alt="tHerd 首頁" class="logo img-fluid" />
      </router-link>
    </div>
    <h1 class="h2 page-title mb-1">建立帳戶</h1>
    <p class="text-muted mb-4">
      輕鬆管理訂單、快速結帳、取得專屬優惠。已經有帳戶了嗎？
      <router-link :to="signIn">前往登入</router-link>
    </p>

    <div class="row g-4">
      <div class="col-lg-8">
        <section v-if="isSent" class="card p-3 p-md-4">
          <h2 class="h5">還差一步：請到信箱收信</h2>
          <p>我們寄了一封信到 <strong>{{ email }}</strong>，請按信裡的連結完成註冊。沒收到的話，請看看垃圾信件匣，並確認信箱沒有打錯；同一個信箱一小時最多寄 5 封。</p>
          <div v-if="confirmMail.sentTo.value" class="alert alert-success">已經重新寄出，幾分鐘內會收到。</div>
          <div v-if="confirmMail.error.value" class="alert alert-danger" role="alert">{{ confirmMail.error.value }}</div>
          <div class="d-flex flex-wrap gap-2">
            <button type="button" class="btn btn-primary" @click="goToSignIn">前往登入</button>
            <button type="button" class="btn btn-outline-secondary" :disabled="!confirmMail.canSend.value" @click="confirmMail.send()">
              {{ confirmMail.buttonText('重新寄送驗證信') }}
            </button>
            <button type="button" class="btn btn-outline-secondary" @click="isSent = false">信箱打錯了，回去修改</button>
          </div>
        </section>

        <section v-else class="card p-3 p-md-4">
          <h2 class="h5 mb-1">註冊帳戶</h2>
          <p class="text-muted">請填寫以下資料，有 <span class="text-danger">*</span> 的必填。</p>

          <form novalidate @submit.prevent="register">
            <div class="row g-3">
              <div class="col-sm-6">
                <label class="form-label" for="reg-last-name">姓氏 <span class="text-danger">*</span></label>
                <input
                  id="reg-last-name"
                  v-model.trim="lastName"
                  class="form-control"
                  maxlength="20"
                  autocomplete="family-name"
                  v-bind="errorAttrs('reg-last-name', touched.lastName && lastNameError)"
                  @blur="touch('lastName')"
                />
                <div id="reg-last-name-error" class="invalid-feedback">{{ lastNameError }}</div>
              </div>

              <div class="col-sm-6">
                <label class="form-label" for="reg-first-name">名字 <span class="text-danger">*</span></label>
                <input
                  id="reg-first-name"
                  v-model.trim="firstName"
                  class="form-control"
                  maxlength="20"
                  autocomplete="given-name"
                  v-bind="errorAttrs('reg-first-name', touched.firstName && firstNameError)"
                  @blur="touch('firstName')"
                />
                <div id="reg-first-name-error" class="invalid-feedback">{{ firstNameError }}</div>
              </div>

              <div class="col-12">
                <label class="form-label" for="reg-email">電子郵件 <span class="text-danger">*</span></label>
                <input
                  id="reg-email"
                  v-model.trim="email"
                  class="form-control"
                  type="email"
                  placeholder="you@example.com"
                  maxlength="256"
                  autocomplete="email"
                  v-bind="errorAttrs('reg-email', touched.email && emailError)"
                  @blur="touch('email')"
                />
                <div id="reg-email-error" class="invalid-feedback">{{ emailError }}</div>
              </div>

              <div class="col-12">
                <label class="form-label" for="reg-password">密碼 <span class="text-danger">*</span></label>
                <PasswordInput id="reg-password" v-model="password" :invalid="touched.password ? passwordMessage : ''" autocomplete="new-password" @blur="touch('password')" />
                <PasswordHints :value="password" />
              </div>

              <div class="col-sm-6">
                <label class="form-label" for="reg-phone">手機號碼 <span class="text-danger">*</span></label>
                <input
                  id="reg-phone"
                  v-model.trim="phoneNumber"
                  class="form-control"
                  placeholder="0900000000"
                  maxlength="10"
                  inputmode="numeric"
                  autocomplete="tel-national"
                  v-bind="errorAttrs('reg-phone', touched.phoneNumber && phoneError)"
                  @blur="touch('phoneNumber')"
                />
                <div id="reg-phone-error" class="invalid-feedback">{{ phoneError }}</div>
              </div>

              <div class="col-sm-6">
                <label class="form-label" for="reg-referral">推薦碼（沒有請留空）</label>
                <input id="reg-referral" v-model.trim="usedReferralCode" class="form-control" maxlength="20" placeholder="例如 REF-1A2B3C4D" />
              </div>

              <fieldset class="col-12">
                <legend class="form-label fs-6">性別 <span class="text-danger">*</span></legend>
                <div class="d-flex flex-wrap gap-2">
                  <template v-for="option in GENDERS" :key="option">
                    <input :id="`reg-gender-${option}`" v-model="gender" type="radio" class="btn-check" name="gender" :value="option" />
                    <label class="btn btn-outline-primary" :for="`reg-gender-${option}`">{{ option }}</label>
                  </template>
                </div>
                <div v-if="touched.gender && genderError" class="invalid-feedback d-block">{{ genderError }}</div>
              </fieldset>
            </div>

            <div v-if="error" class="alert alert-danger mt-3 mb-0" role="alert">{{ error }}</div>
            <div class="d-flex flex-wrap gap-2 mt-4">
              <button class="btn btn-primary px-4" :disabled="busy">{{ busy ? '送出中…' : '註冊' }}</button>
              <button v-if="devRegistration" type="button" class="btn btn-outline-secondary" :disabled="busy" @click="fillTestData">
                填入測試資料（只在本機開發出現）
              </button>
            </div>

            <p class="small text-muted mt-3 mb-0">
              按「註冊」代表您同意我們的
              <a href="/info/terms-of-use" target="_blank">條款和條件</a>與<a href="/info/privacy" target="_blank">隱私政策</a>。
            </p>
          </form>
        </section>
      </div>

      <div class="col-lg-4">
        <aside class="card p-3 p-md-4">
          <h2 class="h5">加入會員可以</h2>
          <ul class="mb-0 ps-3">
            <li>領取優惠券，每天玩遊戲換折扣</li>
            <li>登入後購物車跟著帳號走，換裝置也看得到</li>
            <li>查看訂單進度，線上申請退換貨</li>
            <li>收藏喜歡的商品與品牌</li>
          </ul>
        </aside>
      </div>
    </div>
  </div>
</template>

<script setup>
import { computed, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import PasswordHints from '@/components/modules/user/PasswordHints.vue'
import PasswordInput from '@/components/modules/user/PasswordInput.vue'
import { useMailRequest } from '@/composables/useMailRequest'
import { typedEmail, useSignInLinks } from '@/composables/useSignInLinks'
import { http, errorText } from '@/api/http'
import { GENDERS } from '@/constants/member'
import { devRegistration } from '@/utils/devData'
import { errorAttrs } from '@/utils/fieldError'
import { passwordError } from '@/utils/passwordRules'

const router = useRouter()
const { signIn } = useSignInLinks()

const email = ref(typedEmail())
const password = ref('')
const lastName = ref('')
const firstName = ref('')
const phoneNumber = ref('')
const gender = ref('')
const usedReferralCode = ref('')

const busy = ref(false)
const error = ref('')
const isSent = ref(false)
const confirmMail = useMailRequest('/auth/resend-confirm', email)

// 離開欄位之後才顯示那一欄的錯誤；按註冊時全部顯示
const touched = reactive({ lastName: false, firstName: false, email: false, password: false, phoneNumber: false, gender: false })
const touch = (field) => {
  touched[field] = true
}

const lastNameError = computed(() => (lastName.value ? '' : '請輸入姓氏'))
const firstNameError = computed(() => (firstName.value ? '' : '請輸入名字'))
const emailError = computed(() => {
  if (!email.value) return '請輸入電子郵件'
  return /^\S+@\S+\.\S+$/.test(email.value) ? '' : '電子郵件格式不正確'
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

const goToSignIn = () => router.replace({ ...signIn.value, state: { email: email.value } })
</script>

<style scoped>
.register-page {
  max-width: 1100px;
}
.logo {
  max-height: 50px;
}
</style>
