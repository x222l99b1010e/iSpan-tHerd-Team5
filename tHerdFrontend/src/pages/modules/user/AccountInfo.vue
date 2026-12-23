<template>
  <AccountLayout title="帳號資訊">
        <!-- 會員編號（唯讀） -->
        <el-card shadow="never" class="card">
          <div class="row">
            <div class="icon"><i class="bi bi-person-badge"></i></div>
            <div class="field">
              <div class="label">會員編號</div>
              <div class="value">#{{ auth.user?.userNumberId }}</div>
            </div>
          </div>
        </el-card>

        <!-- 基本資料（可編輯） -->
        <el-card shadow="never" class="card">
          <div class="row">
            <div class="icon"><i class="bi bi-person"></i></div>
            <div class="field flex-1">
              <div class="label">個人資料</div>
              <el-form :model="form" :rules="rules" ref="profileForm" label-width="96px" class="mt-2">
                <el-form-item label="姓氏" prop="lastName">
                  <el-input v-model="form.lastName" maxlength="20" />
                </el-form-item>
                <el-form-item label="名字" prop="firstName">
                  <el-input v-model="form.firstName" maxlength="20" />
                </el-form-item>
                <el-form-item label="電子郵件">
                  <div>
                    <span class="value">{{ email }}</span>
                    <div class="hint">電子郵件是登入帳號，不能自己修改；需要更換請聯絡客服。</div>
                  </div>
                </el-form-item>
                <el-form-item label="手機號碼" prop="phoneNumber">
                  <el-input v-model="form.phoneNumber" maxlength="20" placeholder="0912-345-678" />
                </el-form-item>
                <el-form-item label="住址" prop="address">
                  <el-input v-model="form.address" maxlength="100" />
                </el-form-item>
                <el-form-item label="性別" prop="gender">
                  <el-select v-model="form.gender" placeholder="請選擇">
                    <el-option label="男" value="男" />
                    <el-option label="女" value="女" />
                    <el-option label="不透露" value="不透露" />
                  </el-select>
                </el-form-item>
                <el-form-item label="生日" prop="birthDate">
                  <el-date-picker v-model="form.birthDate" type="date" placeholder="選擇日期" value-format="YYYY-MM-DD" :disabled-date="isFuture" />
                </el-form-item>

                <el-form-item>
                  <el-button :loading="saving" class="teal-reflect-button" @click="saveProfile">儲存變更</el-button>
                </el-form-item>
              </el-form>
            </div>
          </div>
        </el-card>

        <!-- 變更密碼 -->
        <el-card shadow="never" class="card">
          <div class="row">
            <div class="icon"><i class="bi bi-shield-lock"></i></div>
            <div class="field flex-1">
              <div class="label">密碼</div>
              <div class="hint">改完密碼後，這個瀏覽器可以繼續用，其他裝置都要重新登入。用 Google 登入、還沒有密碼的帳號，請先登出，在登入頁按「忘記密碼」設定。</div>
              <el-form :model="pwd" :rules="pwdRules" ref="pwdForm" label-width="96px" class="mt-2">
                <el-form-item label="目前密碼" prop="oldPassword">
                  <el-input v-model="pwd.oldPassword" type="password" show-password maxlength="100" autocomplete="current-password" />
                </el-form-item>
                <el-form-item label="新密碼" prop="newPassword">
                  <el-input v-model="pwd.newPassword" type="password" show-password maxlength="100" autocomplete="new-password" />
                  <PasswordHints :value="pwd.newPassword" />
                </el-form-item>
                <el-form-item label="確認新密碼" prop="confirmNewPassword">
                  <el-input v-model="pwd.confirmNewPassword" type="password" show-password maxlength="100" autocomplete="new-password" />
                </el-form-item>

                <el-form-item>
                  <el-button class="teal-reflect-button" :loading="changing" @click="changePassword">變更密碼</el-button>
                </el-form-item>
              </el-form>
            </div>
          </div>
        </el-card>

        <div class="mt-3">
          <el-button type="danger" link class="delete-link" @click="showDelete = true">刪除帳戶</el-button>
        </div>
    <DeleteAccountDialog v-model="showDelete" />
  </AccountLayout>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { ElMessage } from 'element-plus'
import AccountLayout from '@/components/account/AccountLayout.vue'
import DeleteAccountDialog from '@/components/modules/user/DeleteAccountDialog.vue'
import PasswordHints from '@/components/modules/user/PasswordHints.vue'
import { useAuthStore } from '@/stores/auth'
import { http, errorText } from '@/api/http'
import { passwordError } from '@/utils/passwordRules'

const auth = useAuthStore()
const profileForm = ref(null)
const pwdForm = ref(null)
const saving = ref(false)
const changing = ref(false)
const showDelete = ref(false)

const email = ref('')
const form = reactive({ lastName: '', firstName: '', phoneNumber: '', address: '', gender: '', birthDate: '' })
const rules = {
  lastName: [{ required: true, message: '請輸入姓氏', trigger: 'blur' }],
  firstName: [{ required: true, message: '請輸入名字', trigger: 'blur' }],
}
const isFuture = (date) => date > new Date()

const pwd = reactive({ oldPassword: '', newPassword: '', confirmNewPassword: '' })
const check = (test) => ({ validator: (_, value, done) => done(test(value)), trigger: 'blur' })
const pwdRules = {
  oldPassword: [{ required: true, message: '請輸入目前密碼', trigger: 'blur' }],
  newPassword: [check((value) => (passwordError(value) ? new Error(passwordError(value)) : undefined))],
  confirmNewPassword: [check((value) => (value === pwd.newPassword ? undefined : new Error('兩次輸入的新密碼不一樣')))],
}

async function load() {
  try {
    const { data } = await http.get('/user/me/detail')
    const member = data.data
    email.value = member.email
    for (const key of ['lastName', 'firstName', 'phoneNumber', 'address', 'gender']) form[key] = member[key] ?? ''
    form.birthDate = member.birthDate?.slice(0, 10) ?? ''
  } catch (err) {
    ElMessage.error(errorText(err, '個人資料沒有讀到，請重新整理'))
  }
}

async function saveProfile() {
  if (!(await profileForm.value.validate().catch(() => false))) return
  saving.value = true
  try {
    await http.put('/user/me', { ...form, birthDate: form.birthDate || null })
    ElMessage.success('個人資料已經更新')
    await auth.reloadUser()
  } catch (err) {
    ElMessage.error(errorText(err, '個人資料沒有儲存，請稍後再試'))
  } finally {
    saving.value = false
  }
}

async function changePassword() {
  if (!(await pwdForm.value.validate().catch(() => false))) return
  changing.value = true
  try {
    const { data } = await http.post('/user/change-password', { oldPassword: pwd.oldPassword, newPassword: pwd.newPassword })
    auth.signIn(data.data)
    ElMessage.success('密碼已經變更，其他裝置需要重新登入')
    pwdForm.value.resetFields()
  } catch (err) {
    ElMessage.error(errorText(err, '密碼沒有變更，請稍後再試'))
  } finally {
    changing.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.card {
  margin-bottom: 16px;
  border: 1px solid rgb(77, 180, 193);
  border-radius: 6px;
}
.row {
  display: flex;
  align-items: flex-start;
  gap: 16px;
}
.icon {
  width: 36px;
  text-align: center;
  font-size: 20px;
  color: #4a5568;
}
.field .label {
  font-weight: 700;
  margin-bottom: 4px;
  color: #2c3e50;
}
.value {
  color: #333;
}
.hint {
  font-size: 13px;
  line-height: 1.6;
  color: #6b7280;
}
.delete-link {
  color: #d9534f;
}
</style>
<style src="@/assets/main.css"></style>
