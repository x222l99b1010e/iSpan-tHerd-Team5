<!-- 客服表單，沒有登入也可以送 -->
<template>
  <div class="container narrow py-5">
    <div v-if="sent" class="card text-center p-4" role="status">
      <i class="bi bi-check-circle-fill done main-color-green-text" aria-hidden="true"></i>
      <h1 class="h3 text-center page-title my-3">已經收到您的問題</h1>
      <p class="mb-2">客服的回覆會寄到 <strong>{{ sent.email }}</strong></p>
      <p class="text-muted">表單編號 {{ sent.ticketId }}<template v-if="auth.isAuthenticated">，也可以在「客服紀錄」看回覆與補充說明</template></p>
      <p v-if="sent.attachmentFailed" class="alert alert-warning">附件圖片沒有存進去，問題內容已經收到。需要看圖片時，客服會再和您聯絡。</p>
      <div class="d-flex flex-wrap gap-2 justify-content-center">
        <button type="button" class="btn btn-outline-primary px-4" @click="sent = null">再問一個問題</button>
        <router-link v-if="auth.isAuthenticated" :to="{ name: 'TicketDetail', params: { id: sent.ticketId } }" class="btn btn-primary px-4">查看這筆紀錄</router-link>
        <router-link v-else :to="{ name: 'home' }" class="btn btn-primary px-4">回首頁</router-link>
      </div>
    </div>

    <template v-else>
      <h1 class="h2 text-center mb-2 page-title">客服表單</h1>
      <p class="text-center text-muted">寫下您的問題，客服的回覆會寄到您的信箱。<router-link :to="{ name: 'FaqSearch' }">先看看常見問題</router-link></p>

      <form class="card p-4" novalidate @submit.prevent="submit">
        <div class="mb-3">
          <label class="form-label" for="ticketCategory">問題分類 <span class="text-danger">*</span></label>
          <select id="ticketCategory" v-model="form.categoryId" class="form-select" v-bind="errorAttrs('ticketCategory', errors.categoryId)">
            <option value="" disabled>請選擇</option>
            <option v-for="category in categories" :key="category.categoryId" :value="category.categoryId">{{ category.categoryName }}</option>
          </select>
          <div id="ticketCategory-error" class="invalid-feedback">{{ errors.categoryId }}</div>
          <div v-if="categoryError" class="text-danger small mt-1">{{ categoryError }} <button type="button" class="btn btn-sm btn-primary ms-2" @click="loadCategories">重新載入</button></div>
        </div>

        <div class="mb-3">
          <label class="form-label" for="ticketEmail">電子郵件 <span class="text-danger">*</span></label>
          <input id="ticketEmail" v-model="form.email" type="email" class="form-control" v-bind="errorAttrs('ticketEmail', errors.email)" maxlength="256" autocomplete="email" />
          <div id="ticketEmail-error" class="invalid-feedback">{{ errors.email }}</div>
          <div class="form-text">客服的回覆會寄到這裡</div>
        </div>

        <div class="mb-3">
          <label class="form-label" for="ticketSubject">主旨 <span class="text-danger">*</span></label>
          <input id="ticketSubject" v-model="form.subject" type="text" class="form-control" v-bind="errorAttrs('ticketSubject', errors.subject)" :maxlength="SUBJECT_MAX" />
          <div id="ticketSubject-error" class="invalid-feedback">{{ errors.subject }}</div>
        </div>

        <div class="mb-3">
          <label class="form-label" for="ticketMessage">問題描述 <span class="text-danger">*</span></label>
          <textarea id="ticketMessage" v-model="form.message" rows="6" class="form-control" v-bind="errorAttrs('ticketMessage', errors.message)" :maxlength="MESSAGE_MAX" placeholder="和訂單有關的話，請附上訂單編號"></textarea>
          <div id="ticketMessage-error" class="invalid-feedback">{{ errors.message }}</div>
          <div class="form-text text-end">{{ form.message.length }} / {{ MESSAGE_MAX }}</div>
        </div>

        <div class="mb-3">
          <label class="form-label" for="ticketImage">附上圖片（可以不附，一張 {{ IMAGE_FORMATS }}，最多 {{ IMAGE_MAX_MB }} MB）</label>
          <input id="ticketImage" ref="fileInput" type="file" :accept="IMAGE_ACCEPT" class="form-control" v-bind="errorAttrs('ticketImage', errors.image)" @change="chooseImage" />
          <div id="ticketImage-error" class="invalid-feedback">{{ errors.image }}</div>
          <div v-if="preview" class="d-flex align-items-end gap-2 mt-3">
            <img :src="preview" alt="要附上的圖片" class="preview" />
            <button type="button" class="btn btn-sm btn-outline-secondary" @click="clearImage">移除圖片</button>
          </div>
        </div>

        <div v-if="submitError" class="alert alert-danger" role="alert">{{ submitError }}</div>
        <div v-if="noReply" class="alert alert-warning" role="alert">
          沒有收到回應，您的問題可能已經送出了。填好的內容還在，
          <template v-if="auth.isAuthenticated">請先到<router-link :to="{ name: 'TicketList' }" target="_blank">客服紀錄</router-link>確認，沒有看到再送一次。</template>
          <template v-else>請檢查網路，過幾分鐘再送一次。</template>
        </div>
        <button class="btn btn-primary px-5 mx-auto" :disabled="sending">
          <span v-if="sending" class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>{{ sending ? '送出中…' : '送出' }}
        </button>
      </form>
    </template>
  </div>
</template>

<script setup>
import { onBeforeUnmount, reactive, ref, watch } from 'vue'
import { errorText } from '@/api/http'
import { createTicket, getTicketCategories } from '@/api/modules/cs/tickets'
import { IMAGE_MAX_MB, MESSAGE_MAX, MESSAGE_MIN, SUBJECT_MAX, SUBJECT_MIN } from '@/constants/ticket'
import { useAuthStore } from '@/stores/auth'
import { errorAttrs } from '@/utils/fieldError'
import { IMAGE_ACCEPT, IMAGE_FORMATS, imageError } from '@/utils/imageFiles'

const auth = useAuthStore()
const emptyForm = () => ({ categoryId: '', email: auth.user?.email ?? '', subject: '', message: '' })
const form = reactive(emptyForm())
// 登出或換人時，信箱不能留著上一位會員的
watch(
  () => auth.user?.email ?? '',
  (email, previous) => {
    if (form.email === previous) form.email = email
  },
)
const errors = ref({})
const submitError = ref('')
const noReply = ref(false)
const sending = ref(false)
const sent = ref(null)

const categories = ref([])
const categoryError = ref('')
async function loadCategories() {
  categoryError.value = ''
  try {
    categories.value = await getTicketCategories()
  } catch (err) {
    categoryError.value = errorText(err, '問題分類讀取失敗')
  }
}
loadCategories()

const fileInput = ref(null)
const image = ref(null)
const preview = ref('')

function clearImage() {
  URL.revokeObjectURL(preview.value)
  preview.value = ''
  image.value = null
  if (fileInput.value) fileInput.value.value = ''
}
onBeforeUnmount(clearImage)

function chooseImage(event) {
  const file = event.target.files[0]
  errors.value.image = ''
  if (!file) return clearImage()
  const problem = imageError(file, IMAGE_MAX_MB)
  if (problem) {
    clearImage()
    errors.value.image = problem
    return
  }
  URL.revokeObjectURL(preview.value)
  image.value = file
  preview.value = URL.createObjectURL(file)
}

function check() {
  const found = {}
  if (!form.categoryId) found.categoryId = '請選擇問題分類'
  if (!/^\S+@\S+$/.test(form.email.trim())) found.email = '請輸入收得到回覆的電子郵件'
  if (form.subject.trim().length < SUBJECT_MIN) found.subject = `主旨至少 ${SUBJECT_MIN} 個字`
  if (form.message.trim().length < MESSAGE_MIN) found.message = `問題描述至少 ${MESSAGE_MIN} 個字`
  errors.value = found
  return !Object.keys(found).length
}

async function submit() {
  submitError.value = ''
  noReply.value = false
  if (sending.value || !check()) return
  sending.value = true
  try {
    const result = await createTicket({ ...form, image: image.value })
    sent.value = { ...result, email: form.email.trim() }
    Object.assign(form, emptyForm())
    clearImage()
    window.scrollTo({ top: 0 })
  } catch (err) {
    // 逾時或斷線時不知道有沒有成立，不能說沒有送出
    if (err.response) submitError.value = errorText(err, '沒有送出去，請稍後再試。填好的內容還在')
    else noReply.value = true
  } finally {
    sending.value = false
  }
}
</script>

<style scoped>
.narrow {
  max-width: 640px;
}
.done {
  font-size: 4rem;
  line-height: 1;
}
.preview {
  max-width: 200px;
  max-height: 200px;
  border-radius: var(--radius);
}
</style>
