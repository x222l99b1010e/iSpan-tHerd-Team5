<template>
  <el-dialog v-model="isOpen" title="刪除帳戶" width="min(520px, 92vw)" :close-on-click-modal="false" @open="reset">
    <p><strong>刪除後不能復原。</strong>確定之前請先看過：</p>
    <ul class="notes">
      <li>這個帳號不能再登入，姓名、電子郵件、電話、地址、生日與大頭貼都會清掉。</li>
      <li>購物車、收藏與通知會刪除，還沒用的優惠券也不能再用。</li>
      <li>訂單、退換貨與客服紀錄會保留；寫過的評價與問答會留著，顯示為「已刪除會員」。</li>
      <li>還有訂單或退換貨在處理時不能刪除。</li>
    </ul>
    <el-form label-position="top" @submit.prevent="submit">
      <el-form-item label="登入密碼">
        <el-input v-model="password" type="password" show-password maxlength="100" autocomplete="current-password" />
        <div class="hint">用 Google 登入、還沒有密碼的帳號，請先登出，在登入頁按「忘記密碼」設定一組。</div>
      </el-form-item>
      <el-form-item v-if="needsCode" label="驗證器的 6 位數字，或一組復原碼">
        <el-input v-model.trim="code" maxlength="20" autocomplete="one-time-code" />
      </el-form-item>
      <div v-if="error" class="alert alert-danger py-2 mb-0" role="alert">{{ error }}</div>
    </el-form>
    <template #footer>
      <el-button @click="isOpen = false">取消</el-button>
      <el-button type="danger" :loading="busy" :disabled="!password || (needsCode && !code)" @click="submit">永久刪除我的帳戶</el-button>
    </template>
  </el-dialog>
</template>

<script setup>
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { http, errorText } from '@/api/http'

const isOpen = defineModel({ type: Boolean, required: true })

const auth = useAuthStore()
const router = useRouter()
const password = ref('')
const code = ref('')
const needsCode = ref(false)
const busy = ref(false)
const error = ref('')

async function reset() {
  password.value = ''
  code.value = ''
  error.value = ''
  try {
    const { data } = await http.get('/auth/2fa')
    needsCode.value = data.data.isEnabled
  } catch (err) {
    error.value = errorText(err, '帳號狀態沒有讀到，請關掉視窗再試一次')
  }
}

async function submit() {
  busy.value = true
  error.value = ''
  try {
    await http.post('/user/me/delete', { password: password.value, code: code.value })
    auth.end('logout')
    ElMessage.success('帳戶已經刪除，謝謝您使用 tHerd')
    router.replace({ name: 'home' })
  } catch (err) {
    error.value = errorText(err, '帳戶沒有刪除，請稍後再試')
  } finally {
    busy.value = false
  }
}
</script>

<style scoped>
.notes {
  display: grid;
  gap: 6px;
  margin: 8px 0 16px;
  padding-left: 20px;
  list-style: disc;
}
.hint {
  font-size: 13px;
  line-height: 1.6;
  color: #6b7280;
}
</style>
