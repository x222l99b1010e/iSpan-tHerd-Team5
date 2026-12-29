<template>
  <AccountLayout title="兩步驟驗證">
    <p class="text-muted">
      登入時除了密碼，再輸入手機驗證器 App（Google Authenticator、Microsoft Authenticator、1Password 等）產生的 6 位數字。就算密碼被別人知道，沒有您的手機也登不進來。啟用或停用之後，其他裝置都要重新登入。
    </p>

    <div v-if="loadError" class="alert alert-danger" role="alert">
      {{ loadError }} <button type="button" class="btn btn-sm btn-outline-danger ms-2" @click="load">重新載入</button>
    </div>
    <p v-else-if="!status" class="text-muted">載入中…</p>

    <template v-else>
      <!-- 剛啟用：復原碼只在這時候看得到 -->
      <div v-if="recoveryCodes.length" class="card p-3 mb-3 border-success">
        <h2 class="h5">已經啟用，請保存這 {{ recoveryCodes.length }} 組復原碼</h2>
        <p>手機遺失或換手機時，可以用復原碼代替驗證碼登入，每組只能用一次。<strong>離開這一頁之後就看不到了</strong>，請抄下來或存到密碼管理工具。</p>
        <ul class="codes">
          <li v-for="item in recoveryCodes" :key="item"><code>{{ item }}</code></li>
        </ul>
        <div>
          <button type="button" class="btn btn-outline-secondary" @click="copyCodes">複製全部</button>
        </div>
      </div>

      <!-- 已啟用 -->
      <form v-if="status.isEnabled" class="card p-3" @submit.prevent="disable">
        <h2 class="h5"><span class="badge text-bg-success me-2">已啟用</span>停用兩步驟驗證</h2>
        <p>
          復原碼還剩 {{ status.recoveryCodesLeft }} 組。
          <template v-if="status.recoveryCodesLeft < 3">快用完了，請停用後再重新設定一次，就會有新的復原碼。</template>
          換手機時也請先停用，再用新手機重新設定。
        </p>
        <label class="form-label" for="disable-code">輸入驗證器的 6 位數字，或一組復原碼</label>
        <input id="disable-code" v-model.trim="code" class="form-control code-input" maxlength="20" autocomplete="one-time-code" />
        <div v-if="error" class="alert alert-danger py-2 mt-3 mb-0" role="alert">{{ error }}</div>
        <div class="mt-3">
          <button class="btn btn-outline-danger" :disabled="busy || code.length < 6">{{ busy ? '處理中…' : '停用' }}</button>
        </div>
      </form>

      <div v-else-if="!status.hasPassword" class="alert alert-info">
        這個帳號用 Google 登入，還沒有密碼。要啟用兩步驟驗證，請先登出，在登入頁按「忘記密碼」設定一組密碼。
      </div>

      <!-- 設定第一步：確認是本人 -->
      <form v-else-if="!setup" class="card p-3" @submit.prevent="start">
        <h2 class="h5"><span class="badge text-bg-secondary me-2">未啟用</span>開始設定</h2>
        <label class="form-label" for="setup-password">先輸入登入密碼，確認是您本人</label>
        <div class="password">
          <PasswordInput id="setup-password" v-model="password" autocomplete="current-password" />
        </div>
        <div v-if="error" class="alert alert-danger py-2 mt-3 mb-0" role="alert">{{ error }}</div>
        <div class="mt-3">
          <button class="btn btn-primary" :disabled="busy || !password">{{ busy ? '處理中…' : '下一步' }}</button>
        </div>
      </form>

      <!-- 設定第二步：掃描 -->
      <form v-else class="card p-3" @submit.prevent="enable">
        <h2 class="h5">用驗證器 App 掃描</h2>
        <img v-if="qrCode" :src="qrCode" alt="驗證器要掃描的 QR 碼" class="qr" />
        <p class="small text-muted mt-2">不能掃描時，在 App 選「輸入設定金鑰」，填入：<br /><code class="fs-6">{{ setup.sharedKey }}</code></p>
        <label class="form-label" for="enable-code">輸入 App 顯示的 6 位數字</label>
        <input id="enable-code" v-model.trim="code" class="form-control code-input" maxlength="7" inputmode="numeric" autocomplete="one-time-code" placeholder="000000" />
        <div v-if="error" class="alert alert-danger py-2 mt-3 mb-0" role="alert">{{ error }}</div>
        <div class="mt-3 d-flex gap-2">
          <button class="btn btn-primary" :disabled="busy || code.length < 6">{{ busy ? '驗證中…' : '啟用' }}</button>
          <button type="button" class="btn btn-outline-secondary" :disabled="busy" @click="cancelSetup">取消</button>
        </div>
      </form>
    </template>
  </AccountLayout>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import QRCode from 'qrcode'
import AccountLayout from '@/components/account/AccountLayout.vue'
import PasswordInput from '@/components/modules/user/PasswordInput.vue'
import { http, errorText } from '@/api/http'
import { copyText } from '@/utils/clipboard'
import { toast } from '@/utils/sweetalert'

const status = ref(null)
const loadError = ref('')
const setup = ref(null)
const qrCode = ref('')
const recoveryCodes = ref([])
const password = ref('')
const code = ref('')
const busy = ref(false)
const error = ref('')

async function load() {
  loadError.value = ''
  try {
    const { data } = await http.get('/auth/2fa')
    status.value = data.data
  } catch (e) {
    loadError.value = errorText(e, '沒有讀到目前的設定')
  }
}

async function run(work) {
  busy.value = true
  error.value = ''
  try {
    await work()
    password.value = ''
    code.value = ''
  } catch (e) {
    error.value = errorText(e)
  } finally {
    busy.value = false
  }
}

const start = () =>
  run(async () => {
    const { data } = await http.post('/auth/2fa/setup', { password: password.value })
    qrCode.value = await QRCode.toDataURL(data.data.authenticatorUri, { width: 220, margin: 1 })
    setup.value = data.data
  })

function cancelSetup() {
  setup.value = null
  qrCode.value = ''
  code.value = ''
  error.value = ''
}

const enable = () =>
  run(async () => {
    const { data } = await http.post('/auth/2fa/enable', { code: code.value })
    recoveryCodes.value = data.data
    cancelSetup()
    await load()
  })

const disable = () =>
  run(async () => {
    await http.post('/auth/2fa/disable', { code: code.value })
    recoveryCodes.value = []
    toast('已經停用兩步驟驗證')
    await load()
  })

const copyCodes = () => copyText(recoveryCodes.value.join('\n'))

onMounted(load)
</script>

<style scoped>
.password {
  max-width: 28rem;
}
.code-input {
  max-width: 220px;
}
.qr {
  width: 220px;
  height: 220px;
  padding: 6px;
  border: 1px solid var(--hair);
  border-radius: var(--radius);
}
.codes {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(140px, 1fr));
  gap: 4px 16px;
  padding-left: 1.2rem;
}
</style>
