<template>
  <div ref="element" class="modal fade" tabindex="-1" data-bs-backdrop="static" aria-labelledby="delete-account-title">
    <div class="modal-dialog modal-dialog-scrollable">
      <form class="modal-content" @submit.prevent="submit">
        <div class="modal-header">
          <h2 id="delete-account-title" class="modal-title h5">刪除帳戶</h2>
          <button type="button" class="btn-close" aria-label="關閉" @click="hide"></button>
        </div>
        <div class="modal-body">
          <p><strong>刪除後不能復原。</strong>確定之前請先看過：</p>
          <ul>
            <li>這個帳號不能再登入，姓名、電子郵件、電話、地址、生日與大頭貼都會清掉。</li>
            <li>購物車、收藏與通知會刪除，還沒用的優惠券也不能再用。</li>
            <li>買過的付費文章不能再看。</li>
            <li>訂單、退換貨與客服紀錄會保留；寫過的評價會留著，姓名顯示為「會員」。</li>
            <li>即時客服的對話最多保留 180 天後刪除。</li>
            <li>還有訂單或退換貨在處理時不能刪除。</li>
          </ul>
          <label class="form-label" for="delete-password">登入密碼</label>
          <PasswordInput id="delete-password" v-model="password" autocomplete="current-password" />
          <div class="form-text">用 Google 登入、還沒有密碼的帳號，請先登出，在登入頁按「忘記密碼」設定一組。</div>
          <template v-if="needsCode">
            <label class="form-label mt-3" for="delete-code">驗證器的 6 位數字，或一組復原碼</label>
            <input id="delete-code" v-model.trim="code" class="form-control" maxlength="20" autocomplete="one-time-code" />
          </template>
          <div v-if="error" class="alert alert-danger py-2 mt-3 mb-0" role="alert">{{ error }}</div>
        </div>
        <div class="modal-footer">
          <button type="button" class="btn btn-outline-secondary" @click="hide">取消</button>
          <button class="btn btn-danger" :disabled="busy || !password || (needsCode && !code)">{{ busy ? '刪除中…' : '永久刪除我的帳戶' }}</button>
        </div>
      </form>
    </div>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { http, errorText } from '@/api/http'
import PasswordInput from '@/components/modules/user/PasswordInput.vue'
import { useModal } from '@/composables/useModal'
import { useAuthStore } from '@/stores/auth'
import { toast } from '@/utils/sweetalert'

const { element, show, hide } = useModal()
const auth = useAuthStore()
const router = useRouter()
const password = ref('')
const code = ref('')
const needsCode = ref(false)
const busy = ref(false)
const error = ref('')

async function open() {
  password.value = ''
  code.value = ''
  error.value = ''
  show()
  try {
    const { data } = await http.get('/auth/2fa')
    needsCode.value = data.data.isEnabled
  } catch (err) {
    error.value = errorText(err, '帳號狀態沒有讀到，請關掉視窗再試一次')
  }
}
defineExpose({ open })

async function submit() {
  busy.value = true
  error.value = ''
  try {
    await http.post('/user/me/delete', { password: password.value, code: code.value })
    auth.end('logout')
    toast('帳戶已經刪除，謝謝您使用 tHerd')
    router.replace({ name: 'home' })
  } catch (err) {
    error.value = errorText(err, '帳戶沒有刪除，請稍後再試')
  } finally {
    busy.value = false
  }
}
</script>
