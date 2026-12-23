<template>
  <div>
    <h1 class="visually-hidden">tHerd 健康電商</h1>
    <AdPopup />
    <HeroSection />

    <section class="container py-4">
      <h2 class="h3 fw-bold text-center main-color-green-text mb-3">熱門優惠券</h2>
      <CouponList />
    </section>

    <CategorySection />
    <ProductShowcase />

    <section v-if="topBrands.length" class="container py-5">
      <h2 class="h3 fw-bold text-center main-color-green-text mb-3">銷量 Top 10 品牌</h2>
      <BrandCarousel :brands="topBrands" ranked />
    </section>

    <FeatureSection />
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { getTopBrands } from '@/api/modules/sup/brands'
import AdPopup from '@/components/modules/mkt/AdPopup.vue'
import CouponList from '@/components/modules/mkt/CouponList.vue'
import ProductShowcase from '@/components/modules/prod/list/ProductShowcase.vue'
import BrandCarousel from '@/components/modules/sup/brands/BrandCarousel.vue'
import CategorySection from '@/components/sections/CategorySection.vue'
import FeatureSection from '@/components/sections/FeatureSection.vue'
import HeroSection from '@/components/sections/HeroSection.vue'

const topBrands = ref([])
// 讀不到時整區不顯示
getTopBrands(10).then((brands) => (topBrands.value = brands), () => {})
</script>
