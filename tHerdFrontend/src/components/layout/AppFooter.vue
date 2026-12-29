<!-- 頁尾：網站介紹與各區連結、付款配送與優惠信、版權說明 -->
<template>
  <footer class="main-footer">
    <div class="container py-5">
      <div class="links">
        <div class="about">
          <router-link to="/" class="logo" aria-label="回到首頁"><img src="/homePageIcon/tHerd-header.png" alt="tHerd" /></router-link>
          <p class="mt-3 mb-4">保健食品、運動營養與日常用品，搭配健康文章和食材的營養資料，選購前先了解清楚。</p>
          <h2 class="h6 title">分享 tHerd</h2>
          <ShareLinks path="/" class="share-row" />
        </div>
        <nav v-for="group in LINKS" :key="group.title" :aria-label="group.title">
          <h2 class="h6 title">{{ group.title }}</h2>
          <ul class="list-unstyled mb-0">
            <li v-for="link in group.links" :key="link.text">
              <router-link :to="link.to">{{ link.text }}</router-link>
            </li>
          </ul>
        </nav>
      </div>
    </div>

    <div class="second">
      <div class="container py-4">
        <div class="row g-4">
          <div class="col-sm-6 col-lg-3">
            <h2 class="h6 title">付款方式</h2>
            <ul class="chips list-unstyled mb-0">
              <li><i class="bi bi-credit-card-2-front"></i>信用卡（綠界）</li>
              <li><i class="bi bi-line"></i>LINE Pay（付費文章）</li>
            </ul>
          </div>
          <div class="col-sm-6 col-lg-4">
            <h2 class="h6 title">配送方式</h2>
            <ul v-if="shipping" class="chips list-unstyled mb-0">
              <li v-for="method in shipping.methods" :key="method"><i class="bi bi-truck"></i>{{ method }}</li>
              <li v-if="shipping.freeShippingThreshold"><i class="bi bi-gift"></i>滿 {{ formatPrice(shipping.freeShippingThreshold) }} 免運</li>
            </ul>
            <router-link v-else :to="shippingPage('info')">看配送資訊</router-link>
          </div>
          <div class="col-lg-5">
            <h2 class="h6 title">寄給我最新優惠</h2>
            <form @submit.prevent="offer.send(email.trim())">
              <div class="input-group">
                <input v-model="email" type="email" class="form-control" placeholder="您的信箱" aria-label="您的信箱" autocomplete="email" maxlength="254" required />
                <button class="btn btn-glow" :disabled="!offer.canSend.value">{{ offer.buttonText('寄給我') }}</button>
              </div>
            </form>
            <p class="small mt-2 mb-0" aria-live="polite">
              <template v-if="offer.error.value"><i class="bi bi-exclamation-circle me-1"></i>{{ offer.error.value }}</template>
              <template v-else-if="offer.sentTo.value"><i class="bi bi-check-circle me-1"></i>正在寄到 {{ offer.sentTo.value }}，幾分鐘內會收到。沒有收到的話，請看看垃圾信件匣。</template>
              <template v-else>把目前進行中的優惠寄到信箱，只寄這一次。</template>
            </p>
          </div>
        </div>
      </div>
    </div>

    <div class="container d-flex flex-wrap justify-content-between gap-2 py-3 small">
      <span>© {{ new Date().getFullYear() }} tHerd。{{ DISCLAIMER }}</span>
      <span>
        <router-link :to="{ name: 'privacy' }" class="me-3">隱私政策</router-link>
        <router-link :to="{ name: 'terms' }">條款和條件</router-link>
      </span>
    </div>
  </footer>
</template>

<script setup>
import { ref } from 'vue'
import ShareLinks from '@/components/ui/ShareLinks.vue'
import { useShippingSummary } from '@/composables/modules/sup/useShippingSummary'
import { useMailRequest } from '@/composables/useMailRequest'
import { CATEGORIES, categoryLink } from '@/constants/navigation'
import { DISCLAIMER } from '@/constants/site'
import { formatPrice } from '@/utils/productUtils'

const shippingPage = (tab) => ({ name: 'SupLogisticsInfo', query: { tab } })
const LINKS = [
  { title: '商品分類', links: CATEGORIES.map((item) => ({ text: item.name, to: categoryLink(item.slug, item.productTypeId) })) },
  {
    title: '會員專區',
    links: [
      { text: '我的帳戶', to: { name: 'userme' } },
      { text: '我的訂單', to: { name: 'orders' } },
      { text: '我的優惠券', to: { name: 'rewards' } },
      { text: '我的收藏', to: { name: 'user-favorites' } },
      { text: '翻牌遊戲', to: { name: 'mkt-game' } },
    ],
  },
  {
    title: '健康中心',
    links: [
      { text: '健康文章', to: { name: 'cnt-articles' } },
      { text: '我買過的文章', to: { name: 'cnt-my-articles' } },
      { text: '食材營養查詢', to: { name: 'cnt-nutrition' } },
      { text: '食材營養比較', to: { name: 'cnt-nutrition-compare' } },
    ],
  },
  {
    title: '客戶服務',
    links: [
      { text: '常見問題', to: { name: 'FaqSearch' } },
      { text: '智能客服', to: { name: 'CsChat' } },
      { text: '聯絡我們', to: { name: 'TicketCreate' } },
      { text: '配送資訊', to: shippingPage('info') },
      { text: '運費計算', to: shippingPage('fee') },
      { text: '退貨政策', to: { name: 'ReturnPolicy' } },
      { text: '關於 tHerd', to: { name: 'about' } },
    ],
  },
]

const shipping = useShippingSummary()
const email = ref('')
const offer = useMailRequest('/mkt/ads/mail-latest')
</script>

<style scoped>
.main-footer {
  color: #d3ecef;
  background: var(--panel-gradient);
}
.main-footer a {
  color: #fff;
  text-decoration: none;
}
.main-footer a:hover {
  text-decoration: underline;
}
.title {
  margin-bottom: 0.9rem;
  font-weight: 700;
  color: #b5ecf3;
}

.links {
  display: grid;
  grid-template-columns: 1.7fr repeat(4, 1fr);
  gap: 2rem;
}
.links li {
  margin-bottom: 0.35rem;
}
/* 標誌是深色的，墊一塊淺色才看得清楚 */
.logo {
  display: inline-block;
  padding: 0.5rem 0.9rem;
  background: linear-gradient(145deg, #fff, #d6eef2);
  border-radius: var(--radius);
}
.logo img {
  width: auto;
  height: 46px;
}
.about p {
  max-width: 22rem;
}
.share-row {
  --share-size: 46px;
}

.second {
  background: rgba(1, 38, 46, 0.42);
  border: solid rgba(95, 211, 224, 0.25);
  border-width: 1px 0;
}
.chips {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
}
.chips li {
  padding: 0.3rem 0.7rem;
  font-size: 0.9rem;
  color: #fff;
  background: rgba(95, 211, 224, 0.16);
  border: 1px solid rgba(95, 211, 224, 0.4);
  border-radius: var(--radius-sm);
}
.chips i {
  margin-right: 0.4rem;
  color: var(--glow);
}

@media (max-width: 991.98px) {
  .links {
    grid-template-columns: 1fr 1fr;
  }
  .about {
    grid-column: 1 / -1;
  }
}
</style>
