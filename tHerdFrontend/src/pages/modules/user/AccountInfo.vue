<template>
  <AccountLayout title="帳號資訊">
    <section class="panel">
      <h2 class="panel-title"><i class="bi bi-person-badge me-2"></i>會員編號</h2>
      #{{ auth.user?.userNumberId }}
    </section>

    <form class="panel" novalidate @submit.prevent="saveProfile">
      <h2 class="panel-title"><i class="bi bi-person me-2"></i>個人資料</h2>
      <div class="fields">
        <template v-for="field in TEXT_FIELDS" :key="field.key">
          <label class="col-form-label" :for="`account-${field.key}`">{{ field.label }}</label>
          <div>
            <input
              :id="`account-${field.key}`"
              v-model.trim="form[field.key]"
              class="form-control"
              v-bind="errorAttrs(`account-${field.key}`, profileErrors[field.key])"
              :maxlength="field.max"
              :placeholder="field.placeholder"
              :autocomplete="field.autocomplete"
            />
            <div :id="`account-${field.key}-error`" class="invalid-feedback">{{ profileErrors[field.key] }}</div>
          </div>
        </template>

        <span class="col-form-label">電子郵件</span>
        <div class="col-form-label">
          {{ email }}
          <div class="form-text">電子郵件是登入帳號，不能自己修改；需要更換請聯絡客服。</div>
        </div>

        <label class="col-form-label" for="account-gender">性別</label>
        <div>
          <select id="account-gender" v-model="form.gender" class="form-select short">
            <option v-for="gender in GENDERS" :key="gender">{{ gender }}</option>
          </select>
        </div>

        <label class="col-form-label" for="account-birthday">生日</label>
        <div>
          <input
            id="account-birthday"
            ref="birthday"
            v-model="form.birthDate"
            type="date"
            class="form-control short"
            v-bind="errorAttrs('account-birthday', birthdayError)"
            :max="today"
            autocomplete="bday"
            @input="birthdayError = ''"
          />
          <div id="account-birthday-error" class="invalid-feedback">{{ birthdayError }}</div>
        </div>
      </div>
      <button class="btn btn-primary mt-3" :disabled="saving || !email">{{ saving ? '儲存中…' : '儲存變更' }}</button>
    </form>

    <form class="panel" novalidate @submit.prevent="changePassword">
      <h2 class="panel-title"><i class="bi bi-shield-lock me-2"></i>密碼</h2>
      <p class="form-text">
        改完密碼後，這個瀏覽器可以繼續用，其他裝置都要重新登入。用 Google 登入、還沒有密碼的帳號，請先登出，在登入頁按「忘記密碼」設定。
      </p>
      <div class="fields">
        <label class="col-form-label" for="password-old">目前密碼</label>
        <PasswordInput id="password-old" v-model="pwd.oldPassword" :invalid="passwordErrors.oldPassword" autocomplete="current-password" />
        <label class="col-form-label" for="password-new">新密碼</label>
        <div>
          <PasswordInput id="password-new" v-model="pwd.newPassword" :invalid="passwordErrors.newPassword" autocomplete="new-password" />
          <PasswordHints :value="pwd.newPassword" />
        </div>
        <label class="col-form-label" for="password-confirm">確認新密碼</label>
        <PasswordInput id="password-confirm" v-model="pwd.confirmNewPassword" :invalid="passwordErrors.confirmNewPassword" autocomplete="new-password" />
      </div>
      <button class="btn btn-primary mt-3" :disabled="changing">{{ changing ? '變更中…' : '變更密碼' }}</button>
    </form>

    <button type="button" class="btn btn-outline-danger mt-4" @click="deleteDialog.open()">刪除帳戶</button>
    <DeleteAccountDialog ref="deleteDialog" />
  </AccountLayout>
</template>

<script setup>
import { computed, onMounted, reactive, ref, useTemplateRef } from 'vue'
import { http, errorText } from '@/api/http'
import AccountLayout from '@/components/account/AccountLayout.vue'
import DeleteAccountDialog from '@/components/modules/user/DeleteAccountDialog.vue'
import PasswordHints from '@/components/modules/user/PasswordHints.vue'
import PasswordInput from '@/components/modules/user/PasswordInput.vue'
import { GENDERS } from '@/constants/member'
import { useAuthStore } from '@/stores/auth'
import { errorAttrs } from '@/utils/fieldError'
import { passwordError } from '@/utils/passwordRules'
import { errorToast, toast } from '@/utils/sweetalert'

const TEXT_FIELDS = [
  { key: 'lastName', label: '姓氏', max: 20, autocomplete: 'family-name' },
  { key: 'firstName', label: '名字', max: 20, autocomplete: 'given-name' },
  { key: 'phoneNumber', label: '手機號碼', max: 20, autocomplete: 'tel-national', placeholder: '0912-345-678' },
  { key: 'address', label: '住址', max: 100, autocomplete: 'street-address' },
]

const auth = useAuthStore()
const deleteDialog = useTemplateRef('deleteDialog')

const email = ref('')
const form = reactive({ lastName: '', firstName: '', phoneNumber: '', address: '', gender: '', birthDate: '' })
let version = ''
const now = new Date()
const today = new Date(now - now.getTimezoneOffset() * 60_000).toISOString().slice(0, 10)
const saving = ref(false)
const birthday = useTemplateRef('birthday')
const birthdayError = ref('')

const pwd = reactive({ oldPassword: '', newPassword: '', confirmNewPassword: '' })
const changing = ref(false)

// 按過送出才開始顯示錯誤，之後邊改邊更新
const profileChecked = ref(false)
const passwordChecked = ref(false)
const profileErrors = computed(() =>
  profileChecked.value ? { lastName: form.lastName ? '' : '請輸入姓氏', firstName: form.firstName ? '' : '請輸入名字' } : {},
)
const passwordErrors = computed(() =>
  passwordChecked.value
    ? {
        oldPassword: pwd.oldPassword ? '' : '請輸入目前密碼',
        newPassword: passwordError(pwd.newPassword),
        confirmNewPassword: pwd.confirmNewPassword === pwd.newPassword ? '' : '兩次輸入的新密碼不一樣',
      }
    : {},
)
const hasError = (errors) => Object.values(errors).some(Boolean)

async function load() {
  try {
    const { data } = await http.get('/user/me/detail')
    const member = data.data
    email.value = member.email
    version = member.version
    for (const key of ['lastName', 'firstName', 'phoneNumber', 'address', 'gender']) form[key] = member[key] ?? ''
    form.birthDate = member.birthDate?.slice(0, 10) ?? ''
  } catch (err) {
    errorToast(errorText(err, '個人資料沒有讀到，請重新整理'))
  }
}

async function saveProfile() {
  profileChecked.value = true
  // 只填一部分時瀏覽器給的值是空字串，照送會清掉原本的生日
  birthdayError.value = birthday.value.validity.badInput ? '請把年、月、日都填完整，不填就全部清空' : ''
  if (hasError(profileErrors.value) || birthdayError.value) return
  saving.value = true
  try {
    const { data } = await http.put('/user/me', { ...form, birthDate: form.birthDate || null, version })
    version = data.data
    toast('個人資料已經更新')
  } catch (err) {
    return errorToast(errorText(err, '個人資料沒有儲存，請稍後再試'))
  } finally {
    saving.value = false
  }
  try {
    await auth.reloadUser()
  } catch {
    // 資料已經存好，只有頁首的姓名要等重新整理才會更新
  }
}

async function changePassword() {
  passwordChecked.value = true
  if (hasError(passwordErrors.value)) return
  changing.value = true
  try {
    const { data } = await http.post('/user/change-password', { oldPassword: pwd.oldPassword, newPassword: pwd.newPassword })
    auth.signIn(data.data)
    toast('密碼已經變更，其他裝置需要重新登入')
    Object.assign(pwd, { oldPassword: '', newPassword: '', confirmNewPassword: '' })
    passwordChecked.value = false
  } catch (err) {
    errorToast(errorText(err, '密碼沒有變更，請稍後再試'))
  } finally {
    changing.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.panel {
  padding: 1.25rem;
  margin-bottom: 1rem;
}
.panel-title {
  margin-bottom: 0.75rem;
  font-size: 1rem;
  font-weight: 700;
  color: var(--bs-body-color);
}
.fields {
  display: grid;
  grid-template-columns: 7rem minmax(0, 28rem);
  gap: 0.75rem 1rem;
}
.short {
  max-width: 12rem;
}

@media (max-width: 575.98px) {
  .fields {
    grid-template-columns: minmax(0, 1fr);
    gap: 0.25rem;
  }
}
</style>
