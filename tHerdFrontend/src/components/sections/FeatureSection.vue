<template>
  <section class="py-5">
    <div class="container">
      <SectionHeading title="在 tHerd 購物" />
      <div class="row g-4">
        <div v-for="feature in FEATURES" :key="feature.title" class="col-6 col-lg-3">
          <router-link :to="feature.to" class="feature">
            <i class="bi icon" :class="feature.icon"></i>
            <h3 class="h5">{{ feature.title }}</h3>
            <p class="mb-0">{{ feature.text }}</p>
          </router-link>
        </div>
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
.feature {
  display: block;
  height: 100%;
  padding: 1.5rem 0.75rem;
  color: #212529;
  text-align: center;
  text-decoration: none;
  border-radius: 1rem;
  transition: background-color 0.2s ease;
}
.feature:hover {
  background: #f2f9fa;
}
.icon {
  font-size: 3rem;
  color: var(--main-color);
}
</style>
