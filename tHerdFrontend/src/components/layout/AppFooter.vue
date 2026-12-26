<template>
  <footer class="main-footer pt-5 pb-4">
    <div class="container">
      <div class="row g-4">
        <nav v-for="group in LINKS" :key="group.title" class="col-6 col-lg-3" :aria-label="group.title">
          <h2 class="h5 mb-3">{{ group.title }}</h2>
          <ul class="list-unstyled mb-0">
            <li v-for="link in group.links" :key="link.text" class="mb-1">
              <router-link :to="link.to">{{ link.text }}</router-link>
            </li>
          </ul>
        </nav>

        <div class="col-12 col-lg-6">
          <h2 class="h5 mb-3">寄給我最新優惠</h2>
          <form class="offer" @submit.prevent="offer.send(email.trim())">
            <div class="input-group">
              <input v-model="email" type="email" class="form-control" placeholder="您的信箱" aria-label="您的信箱" autocomplete="email" maxlength="254" required />
              <button class="btn send" :disabled="!offer.canSend.value">{{ offer.buttonText('寄給我') }}</button>
            </div>
          </form>
          <p class="small mt-2 mb-0" aria-live="polite">
            <template v-if="offer.error.value"><i class="bi bi-exclamation-circle me-1"></i>{{ offer.error.value }}</template>
            <template v-else-if="offer.sentTo.value"><i class="bi bi-check-circle me-1"></i>已寄到 {{ offer.sentTo.value }}，請查看信箱。</template>
            <template v-else>把目前進行中的優惠寄到信箱，只寄這一次。</template>
          </p>
        </div>
      </div>

      <hr class="my-4" />

      <div class="d-flex flex-wrap justify-content-between gap-2 small">
        <span>© {{ new Date().getFullYear() }} tHerd。{{ DISCLAIMER }}</span>
        <span>
          <router-link :to="{ name: 'privacy' }" class="me-3">隱私政策</router-link>
          <router-link :to="{ name: 'terms' }">條款和條件</router-link>
        </span>
      </div>
    </div>
  </footer>
</template>

<script setup>
import { ref } from 'vue'
import { useMailRequest } from '@/composables/useMailRequest'
import { DISCLAIMER } from '@/constants/site'

const shipping = (tab) => ({ name: 'SupLogisticsInfo', query: { tab } })
const LINKS = [
  {
    title: '客戶服務',
    links: [
      { text: '常見問題', to: { name: 'FaqSearch' } },
      { text: '智能客服', to: { name: 'CsChat' } },
      { text: '聯絡我們', to: { name: 'TicketCreate' } },
      { text: '關於 tHerd', to: { name: 'about' } },
    ],
  },
  {
    title: '購物說明',
    links: [
      { text: '配送資訊', to: shipping('info') },
      { text: '運費計算', to: shipping('fee') },
      { text: '退貨政策', to: { name: 'ReturnPolicy' } },
    ],
  },
]

const email = ref('')
const offer = useMailRequest('/mkt/ads/mail-latest')
</script>

<style scoped>
.main-footer {
  color: #fff;
  background: var(--panel-gradient);
}
.main-footer a {
  color: #fff;
  text-decoration: none;
}
.main-footer a:hover {
  text-decoration: underline;
}
.offer {
  max-width: 420px;
}
.send {
  font-weight: 700;
  color: var(--ink);
  background: var(--glow);
}
</style>
