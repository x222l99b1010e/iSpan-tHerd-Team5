<template>
  <section class="py-5">
    <div class="container">
      <SectionHeading title="在 tHerd 購物" />
      <div class="features">
        <router-link v-for="feature in FEATURES" :key="feature.title" :to="feature.to" class="feature">
          <i class="bi icon" :class="feature.icon"></i>
          <h3 class="h5 fw-bold mt-2">{{ feature.title }}</h3>
          <p class="mb-0">{{ feature.text }}</p>
        </router-link>
      </div>
    </div>
  </section>
</template>

<script setup>
import SectionHeading from '@/components/ui/SectionHeading.vue'

const FEATURES = [
  { title: '滿額免運', text: '看各種配送方式的運費與免運門檻', icon: 'bi-truck', to: '/sup/logistics-info' },
  { title: '7 天退貨', text: '收到商品 7 天內可以申請退換貨', icon: 'bi-arrow-clockwise', to: '/return-policy' },
  { title: '客服中心', text: '先查常見問題，查不到再找客服', icon: 'bi-headset', to: '/cs/faq' },
  { title: '營養資料庫', text: '查詢並比較各種食材的營養成分', icon: 'bi-clipboard-data', to: '/cnt/nutrition' },
]
</script>

<style scoped>
/* 四格之間只用細線分開 */
.features {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  border: solid var(--hair);
  border-width: 1px 0;
}
.feature {
  padding: 1.5rem;
  color: var(--bs-body-color);
  text-decoration: none;
  border-left: 1px solid var(--hair);
  transition: background-color 0.2s ease;
}
.feature:first-child {
  border-left: 0;
}
.feature:hover {
  background: rgba(255, 255, 255, 0.75);
}
.icon {
  font-size: 1.9rem;
  color: var(--main-color);
}

@media (max-width: 991.98px) {
  .features {
    grid-template-columns: 1fr 1fr;
  }
  .feature {
    padding: 1.1rem 0.9rem;
  }
  .feature:nth-child(odd) {
    border-left: 0;
  }
  .feature:nth-child(n + 3) {
    border-top: 1px solid var(--hair);
  }
}
</style>
