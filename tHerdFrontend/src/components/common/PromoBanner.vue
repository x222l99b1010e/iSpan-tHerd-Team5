<!-- 最上方的翻牌遊戲橫幅與分享按鈕 -->
<template>
  <div class="promo-banner main-color-green py-2">
    <div class="banner-inner">
      <button type="button" class="btn btn-sm main-color-white rounded-pill px-3" @click="goToGame">前往遊戲頁面</button>
      <span><strong class="label">|會員福利|</strong> 挑戰翻牌遊戲，贏取專屬獎勵！</span>
      <button type="button" class="btn btn-sm main-color-white rounded-pill px-3 ms-auto" aria-label="分享這一頁" @click="share"><i class="bi bi-share"></i></button>
    </div>
  </div>
</template>

<script setup>
import { useRouter } from 'vue-router'
import Swal from 'sweetalert2'
import { useAuthStore } from '@/stores/auth'
import { toast } from '@/utils/sweetalert'

const router = useRouter()
const auth = useAuthStore()

async function goToGame() {
  if (auth.isAuthenticated) return router.push({ name: 'mkt-game' })

  const { isConfirmed } = await Swal.fire({
    icon: 'warning',
    title: '請先登入會員',
    text: '登入後才能參加遊戲活動並獲取專屬獎勵！',
    confirmButtonText: '前往登入',
    confirmButtonColor: 'rgb(0, 112, 131)',
    showCancelButton: true,
    cancelButtonText: '稍後再說',
  })
  if (isConfirmed) router.push({ name: 'userlogin', query: { redirect: '/mkt/game' } })
}

/** 手機打開系統的分享選單，其他裝置複製網址 */
async function share() {
  const url = window.location.href
  try {
    if (navigator.share) await navigator.share({ title: document.title, url })
    else {
      await navigator.clipboard.writeText(url)
      toast('已複製這一頁的網址')
    }
  } catch (err) {
    // 使用者自己關掉分享選單不算失敗
    if (err.name !== 'AbortError') toast('無法複製網址，請從網址列複製', 'warning')
  }
}
</script>

<style scoped>
.banner-inner {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  max-width: 1200px;
  margin: 0 auto;
  padding: 0 15px;
}
.banner-inner .btn {
  flex-shrink: 0;
}
.label {
  color: #c5f0f5;
}
@media (max-width: 575px) {
  .banner-inner {
    font-size: 0.85rem;
  }
}
</style>
