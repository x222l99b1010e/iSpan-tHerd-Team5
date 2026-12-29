<template>
  <AccountLayout title="儀表板">
    <template v-if="me">
        <section class="panel base-card">
          <div class="base-card__left">
            <div class="avatar">
              <svg v-if="!avatarUrl" viewBox="0 0 56 56">
                <circle cx="28" cy="28" r="28" fill="#FFF"></circle>
                <path fill="#D8D8D8"
                  d="M28 0c15.464 0 28 12.536 28 28S43.464 56 28 56 0 43.464 0 28 12.536 0 28 0zm-.039 29.647c-13.896 0-21.864 7.56-17.5 12.666 4.365 5.105 10.278 8.443 17.5 8.443 7.223 0 13.136-3.338 17.5-8.443 4.365-5.105-3.603-12.666-17.5-12.666zM27.96 5.56c-4.64 0-8.4 3.898-8.4 8.707 0 4.808 3.76 9.588 8.4 9.588 4.639 0 8.4-4.78 8.4-9.588 0-4.809-3.761-8.707-8.4-8.707z" />
              </svg>
              <img v-else :src="avatarUrl" alt="我的大頭貼" />
            </div>

            <div class="d-flex flex-wrap gap-2 avatar-actions">
              <button type="button" class="btn btn-sm btn-primary" :disabled="uploading" @click="openFileDialog">{{ uploading ? '上傳中…' : '上傳/更換大頭貼' }}</button>
              <button type="button" class="btn btn-sm btn-outline-danger" :disabled="!avatarUrl || removing" @click="removeAvatar">移除</button>
              <input ref="fileInput" class="d-none" type="file" :accept="IMAGE_ACCEPT" aria-label="選擇大頭貼" @change="onFileChange" />
              <div class="w-100 text-muted small">可以用 {{ IMAGE_FORMATS }}，最多 {{ MAX_AVATAR_MB }} MB。</div>
            </div>

            <div class="base-info">
              <div class="hello">嗨，{{ me.name || '會員' }}！</div>
              <div class="joined">{{ joinedAt }} 加入</div>
              <div class="meta">
                <span>會員編號：#{{ me.userNumberId }}</span>
                <span v-if="staffRoles">身分：{{ staffRoles }}</span>
              </div>
            </div>
          </div>
          <div class="base-card__right">
            <router-link :to="{ name: 'home' }" class="btn btn-outline-primary me-2">回首頁</router-link>
            <button type="button" class="btn btn-outline-secondary" @click="signOut">登出</button>
          </div>
        </section>

        <MemberRankCard />

        <section v-if="profile?.referralCode || profile?.usedReferralCode" class="panel referral-card">
          <div v-if="profile.referralCode" class="referral">
            <div class="code-box">
              <div class="label">我的推薦碼</div>
              <div class="code">{{ profile.referralCode }}</div>
            </div>
            <div class="action">
              <button type="button" class="btn btn-primary" @click="copyText(profile.referralCode, { done: '已複製推薦碼' })"><i class="bi bi-copy me-1"></i>複製</button>
              <div class="hint">朋友註冊時填這組推薦碼，就能領一張優惠券。</div>
            </div>
          </div>

          <div v-if="profile.usedReferralCode" class="referral">
            <div class="code-box">
              <div class="label">註冊時填的推薦碼</div>
              <div class="code">{{ profile.usedReferralCode }}</div>
            </div>
            <div class="action">
              <button type="button" class="btn btn-primary" :disabled="claiming" @click="claimReferralCoupon">領取推薦碼優惠券</button>
              <div class="hint">每人限領一次，領到後在「我的優惠券」查看。</div>
            </div>
          </div>
        </section>

        <!-- 功能磚 -->
        <div class="feature-grid">
          <router-link v-for="feature in FEATURES" :key="feature.name" :to="{ name: feature.name }" class="panel panel-link feature">
            <div class="title">{{ feature.title }}</div>
            <div class="desc">{{ feature.text }}</div>
          </router-link>
        </div>

    </template>
  </AccountLayout>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue'
import { useAuthStore } from '@/stores/auth'
import AccountLayout from '@/components/account/AccountLayout.vue'
import MemberRankCard from '@/components/modules/user/MemberRankCard.vue'
import { http, errorText, UPLOAD_TIMEOUT } from '@/api/http'
import { useSignOut } from '@/composables/useSignOut'
import { copyText } from '@/utils/clipboard'
import { formatDate } from '@/utils/dateFormat'
import { IMAGE_ACCEPT, IMAGE_FORMATS, imageError } from '@/utils/imageFiles'
import { confirm, error, errorToast, success, toast } from '@/utils/sweetalert'

const MAX_AVATAR_MB = 5
const FEATURES = [
  { name: 'orders', title: '訂單', text: '查看訂單進度、申請退換貨。' },
  { name: 'cnt-home', title: '健康中心', text: '看健康文章，查詢食材的營養成分。' },
  { name: 'mkt-coupons', title: '優惠券', text: '領取優惠券，結帳時折抵。' },
]

const auth = useAuthStore()
const signOut = useSignOut()

const me = computed(() => auth.user)
const profile = ref(null)
const claiming = ref(false)

const avatarUrl = ref('')
const uploading = ref(false)
const removing  = ref(false)
const fileInput = ref(null)

const joinedAt = computed(() => formatDate(profile.value?.createdDate))
// 一般會員不用標，員工才顯示
const staffRoles = computed(() => me.value.roles.filter((role) => role !== 'Member').join('、'))

async function loadProfile() {
  try {
    const { data } = await http.get('/user/me/detail')
    profile.value = data.data
  } catch (err) {
    errorToast(errorText(err, '會員資料沒有讀到，請重新整理'))
  }
}

async function claimReferralCoupon() {
  if (claiming.value) return
  claiming.value = true
  try {
    const { data } = await http.post('/mkt/coupon/invite/claim')
    success(`「${data.data}」已放進您的優惠券`, '領取成功')
  } catch (err) {
    error(errorText(err, '領取失敗，請稍後再試'), '沒有領到')
  } finally {
    claiming.value = false
  }
}

function openFileDialog() {
  if (fileInput.value) fileInput.value.click()
}
async function loadAvatar() {
  try {
    const { data } = await http.get('/user/avatar')
    avatarUrl.value = data.data?.fileUrl ?? ''
  } catch {
    // 沒讀到就顯示預設圖案
    avatarUrl.value = ''
  }
}
async function onFileChange(e) {
  const input = e.target
  const file = input?.files?.[0]
  if (!file) return
  const problem = imageError(file, MAX_AVATAR_MB)
  if (problem) {
    input.value = ''
    return errorToast(problem)
  }
  const form = new FormData()
  form.append('file', file)
  uploading.value = true
  try {
    const { data } = await http.post('/user/avatar', form, { timeout: UPLOAD_TIMEOUT })
    avatarUrl.value = data.data.fileUrl
    toast('大頭貼已更新')
  } catch (err) {
    errorToast(errorText(err, '上傳失敗，請稍後再試'))
  } finally {
    uploading.value = false
    if (input) input.value = ''
  }
}
async function removeAvatar() {
  if (!avatarUrl.value) return
  if (!(await confirm('移除之後不能復原，要用時請重新上傳。', '移除大頭貼？', { confirmText: '移除', danger: true }))) return
  try {
    removing.value = true
    await http.delete('/user/avatar')
    avatarUrl.value = ''
    toast('已移除大頭貼')
  } catch (err) {
    errorToast(errorText(err, '移除失敗，請稍後再試'))
  } finally {
    removing.value = false
  }
}

onMounted(() => {
  loadProfile()
  loadAvatar()
})
</script>

<style scoped>
/* 基本資料卡視覺微調 */
.base-card {
  display:flex; flex-wrap:wrap; align-items:center; justify-content:space-between; gap:16px; padding:16px;
}
.base-card__left { display:flex; flex-wrap:wrap; align-items:center; gap:16px; }

/* 頭像邊框與底色呼應側欄 */
.avatar {
  width:98px; height:98px; flex-shrink:0; border-radius:50%; overflow:hidden;
  background: rgba(77, 180, 193, 0.06);
  border: 1px solid rgba(77, 180, 193, 0.35);
  display:flex; align-items:center; justify-content:center;
}
.avatar img { width:98px; height:98px; object-fit:cover; border-radius:50%; }

/* 文字色階與側欄一致 */
.base-info .hello { font-weight:600; margin-bottom:4px; color: var(--bs-body-color); }
.base-info .joined { font-size:12px; color: var(--bs-secondary-color); margin-bottom:6px; }
.base-info .meta { display:flex; gap:14px; flex-wrap: wrap; font-size:14px; color: var(--bs-body-color); }

/* 推薦卡：沿用淺青底與虛線邊 */
.referral-card { display:grid; gap:16px; margin-top:16px; padding:16px; }
.referral { display:flex; align-items:center; gap:16px; flex-wrap:wrap; }
.code-box {
  background: rgba(77, 180, 193, 0.06);
  border: 1px dashed rgba(77, 180, 193, 0.5);
  border-radius: var(--radius);
  padding: 12px 16px;
  min-width: 260px;
}
.code-box .label { font-size:12px; color: var(--bs-secondary-color); }
.code-box .code { font-size:20px; font-weight:700; margin-top:4px; letter-spacing:1px; color: var(--bs-body-color); }
.action { display:flex; flex:1 1 280px; flex-wrap:wrap; align-items:center; gap:12px; }

/* 功能磚：hover 與側欄 hover 呼應 */
.feature-grid { margin-top:20px; display:grid; grid-template-columns: repeat(3, 1fr); gap:16px; }
.feature { padding:16px; }
.feature .title { font-weight:700; margin-bottom:6px; color: var(--bs-body-color); }
.feature .desc { color: var(--bs-secondary-color); font-size:14px; }

@media (max-width: 768px) {
  .feature-grid { grid-template-columns: 1fr; }
}
</style>
