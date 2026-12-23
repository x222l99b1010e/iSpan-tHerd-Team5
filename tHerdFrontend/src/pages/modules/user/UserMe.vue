<template>
  <AccountLayout title="儀表板">
    <template v-if="me">
        <section class="base-card">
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
              <button type="button" class="btn btn-sm teal-reflect-button" :disabled="uploading" @click="openFileDialog">{{ uploading ? '上傳中…' : '上傳/更換大頭貼' }}</button>
              <button type="button" class="btn btn-sm btn-outline-danger" :disabled="!avatarUrl || removing" @click="removeAvatar">移除</button>
              <input ref="fileInput" class="d-none" type="file" accept="image/*" aria-label="選擇大頭貼" @change="onFileChange" />
              <div class="w-100 text-muted small">支援圖片檔，最多 {{ MAX_AVATAR_MB }} MB。</div>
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
            <router-link :to="{ name: 'home' }" class="btn silver-reflect-button me-2">回首頁</router-link>
            <button type="button" class="btn silver-reflect-button" @click="signOut">登出</button>
          </div>
        </section>

        <!-- 等級 / 回饋率 / 使用推薦碼 & 領券卡 -->
        <section class="referral-card">
          <div class="referral-card__header">
            <div class="title">會員等級</div>
            <div class="desc">
              <span class="rank-name">{{ memberRank?.rankName || '—' }}</span>
              <span v-if="memberRank" class="rebate">（回饋 {{ rebatePercent }}%）</span>
            </div>
          </div>

          <div class="referral-card__body">
            <div class="code-box">
              <div class="label">已使用的推薦碼</div>
              <div class="code">{{ profile?.usedReferralCode || '—' }}</div>
            </div>

            <div class="claim">
              <button type="button" class="btn teal-reflect-button" :disabled="!profile?.usedReferralCode || claiming" @click="claimReferralCoupon">領取推薦碼優惠券</button>
              <div class="hint">＊需先有「已使用的推薦碼」才可領取。</div>
            </div>
          </div>
        </section>

        <!-- 功能磚 -->
        <div class="feature-grid">
          <router-link v-for="feature in FEATURES" :key="feature.name" :to="{ name: feature.name }" class="feature">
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
import { http, errorText, UPLOAD_TIMEOUT } from '@/api/http'
import { useSignOut } from '@/composables/useSignOut'
import { formatDate } from '@/utils/dateFormat'
import { errorToast, toast } from '@/utils/sweetalert'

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
const memberRank = ref(null)
const claiming = ref(false)

const avatarUrl = ref('')
const uploading = ref(false)
const removing  = ref(false)
const fileInput = ref(null)

const joinedAt = computed(() => formatDate(profile.value?.createdDate))
// 後端給的是每消費 1 元回饋幾元，0.01 就是 1%
const rebatePercent = computed(() => Number((memberRank.value.rebateRate * 100).toFixed(2)))
// 一般會員不用標，員工才顯示
const staffRoles = computed(() => me.value.roles.filter((role) => role !== 'Member').join('、'))

async function loadProfile() {
  try {
    const { data } = await http.get('/user/me/detail')
    profile.value = data.data
    const rank = await http.get(`/user/member-ranks/${encodeURIComponent(data.data.memberRankId)}`)
    memberRank.value = rank.data.data
  } catch (err) {
    errorToast(errorText(err, '會員資料沒有讀到，請重新整理'))
  }
}

async function claimReferralCoupon() {
  if (claiming.value) return
  claiming.value = true
  try {
    const { data } = await http.post('/mkt/coupon/invite/claim')
    toast(`已領取「${data.data}」，可以在我的優惠券或結帳時使用`)
  } catch (err) {
    errorToast(errorText(err, '領取失敗，請稍後再試'))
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
  if (!file.type?.startsWith('image/')) {
    input.value = ''
    return errorToast('大頭貼只能用圖片檔案')
  }
  if (file.size > MAX_AVATAR_MB * 1024 * 1024) {
    input.value = ''
    return errorToast(`圖片最多 ${MAX_AVATAR_MB} MB`)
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
.base-card,
.referral-card,
.feature {
  border: 1px solid rgb(77, 180, 193);
  border-radius: 6px;
  background: #fff;
}

/* 基本資料卡視覺微調 */
.base-card {
  display:flex; flex-wrap:wrap; align-items:center; justify-content:space-between; gap:16px; padding:16px;
  /* 內側左緣加入與 sidebar active 類似的細線意象（更淡一點） */
  box-shadow: inset 3px 0 0 0 rgba(0, 112, 131, 0.2);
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
.base-info .hello { font-weight:600; margin-bottom:4px; color:#2c3e50; }
.base-info .joined { font-size:12px; color:#4a5568; margin-bottom:6px; }
.base-info .meta { display:flex; gap:14px; flex-wrap: wrap; font-size:14px; color:#333; }

/* 推薦卡：沿用淺青底與虛線邊 */
.referral-card { margin-top:16px; padding:16px; }
.referral-card__header { display:flex; align-items:baseline; gap:12px; margin-bottom:10px; }
.referral-card .title { font-weight:700; color:#2c3e50; }
.referral-card .desc { color:#333; }
.rank-name { font-weight:600; }
.rebate { color:#2f7a2a; }

.referral-card__body { display:flex; justify-content:space-between; gap:16px; flex-wrap:wrap; }
.code-box {
  background: rgba(77, 180, 193, 0.06);
  border: 1px dashed rgba(77, 180, 193, 0.5);
  border-radius: 8px;
  padding: 12px 16px;
  min-width: 260px;
}
.code-box .label { font-size:12px; color:#4a5568; }
.code-box .code { font-size:20px; font-weight:700; margin-top:4px; letter-spacing:1px; color:#2c3e50; }
.claim { display:flex; align-items:center; gap:12px; }

/* 功能磚：hover 與側欄 hover 呼應 */
.feature-grid { margin-top:20px; display:grid; grid-template-columns: repeat(3, 1fr); gap:16px; }
.feature { padding:16px; text-decoration:none; transition: transform .12s ease, box-shadow .12s ease, background-color .12s ease, border-color .12s ease; }
.feature .title { font-weight:700; margin-bottom:6px; color:#2c3e50; }
.feature .desc { color:#4a5568; font-size:14px; }
.feature:hover {
  background-color: rgba(77, 180, 193, 0.08);
  border-color: rgba(77, 180, 193, 0.35);
  transform: translateY(-1px);
}

@media (max-width: 768px) {
  .feature-grid { grid-template-columns: 1fr; }
}
</style>
