<!-- 網站最上方的兩排橫幅：會員活動與分享按鈕、購物須知與客服連結 -->
<template>
  <div class="deep-bar promo-banner">
    <div class="container line">
      <span><strong class="label">|會員福利|</strong> 挑戰翻牌遊戲，贏取專屬獎勵！</span>
      <button type="button" class="btn btn-sm btn-glow play" @click="goToGame"><i class="bi bi-controller me-1"></i>前往遊戲</button>
      <span class="ms-auto d-none d-lg-inline">分享這一頁</span>
      <ShareLinks class="share-row" />
    </div>
    <div class="services">
      <div class="container line">
        <router-link v-for="item in promises" :key="item.text" :to="item.to" class="service"><i class="bi" :class="item.icon"></i>{{ item.text }}</router-link>
        <nav class="help" aria-label="客戶服務">
          <router-link v-for="link in HELP" :key="link.text" :to="link.to">{{ link.text }}</router-link>
        </nav>
      </div>
    </div>
  </div>
</template>

<script setup>
import { computed } from 'vue'
import { useRouter } from 'vue-router'
import Swal from 'sweetalert2'
import ShareLinks from '@/components/ui/ShareLinks.vue'
import { useShippingSummary } from '@/composables/modules/sup/useShippingSummary'
import { useAuthStore } from '@/stores/auth'
import { formatPrice } from '@/utils/productUtils'

const HELP = [
  { text: '常見問題', to: { name: 'FaqSearch' } },
  { text: '智能客服', to: { name: 'CsChat' } },
  { text: '聯絡我們', to: { name: 'TicketCreate' } },
  { text: '關於 tHerd', to: { name: 'about' } },
]

const shipping = useShippingSummary()
const promises = computed(() => [
  {
    text: shipping.value?.freeShippingThreshold ? `滿 ${formatPrice(shipping.value.freeShippingThreshold)} 免運` : '滿額免運',
    icon: 'bi-truck',
    to: { name: 'SupLogisticsInfo', query: { tab: 'fee' } },
  },
  { text: '7 天退貨', icon: 'bi-arrow-counterclockwise', to: { name: 'ReturnPolicy' } },
  { text: '會員優惠券', icon: 'bi-ticket-perforated', to: { name: 'mkt-coupons' } },
  { text: '營養資料庫', icon: 'bi-clipboard-data', to: { name: 'cnt-nutrition' } },
])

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
</script>

<style scoped>
.promo-banner {
  font-size: 0.9rem;
}
.line {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  min-height: 42px;
  padding-top: 0.3rem;
  padding-bottom: 0.3rem;
}
.label {
  color: #c5f0f5;
}
.play {
  flex-shrink: 0;
}
.share-row {
  --share-size: 30px;
}

.services {
  background: rgba(1, 38, 46, 0.45);
  border-top: 1px solid rgba(95, 211, 224, 0.28);
}
.services .line {
  gap: 0.4rem 1.75rem;
  min-height: 34px;
}
.services a {
  color: #dff6f9;
  text-decoration: none;
  white-space: nowrap;
}
.services a:hover {
  color: #fff;
  text-decoration: underline;
}
.service i {
  margin-right: 0.4rem;
  color: var(--glow);
}
.help {
  display: flex;
  gap: 1.25rem;
  margin-left: auto;
}

/* 小螢幕放不下客服連結與分享按鈕，頁尾都有 */
@media (max-width: 991.98px) {
  .help,
  .share-row {
    display: none;
  }
  .play {
    margin-left: auto;
  }
  .services .line {
    justify-content: space-between;
  }
}
@media (max-width: 575.98px) {
  .promo-banner {
    font-size: 0.8rem;
  }
  .service:nth-child(n + 4) {
    display: none;
  }
}
</style>
