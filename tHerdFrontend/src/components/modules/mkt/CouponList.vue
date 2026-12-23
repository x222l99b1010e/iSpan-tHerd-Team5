<!-- 可以領的優惠券。哪些可以領由後端決定 -->
<template>
  <div v-if="!auth.isAuthenticated" class="text-center py-3">
    <p class="text-muted fs-5">登入會員就可以查看和領取優惠券</p>
    <router-link class="btn teal-reflect-button" :to="{ name: 'userlogin', query: { redirect: route.fullPath } }">登入會員</router-link>
  </div>
  <div v-else-if="state === 'loading'" class="text-center py-3">
    <div class="spinner-border main-color-green-text" role="status"><span class="visually-hidden">載入中</span></div>
  </div>
  <div v-else-if="state === 'error'" class="text-center py-3 text-muted">
    優惠券讀取失敗
    <button type="button" class="btn btn-link p-0 align-baseline" @click="load">再試一次</button>
  </div>
  <p v-else-if="!coupons.length" class="text-center py-3 text-muted">目前沒有可以領取的優惠券</p>

  <div v-else class="coupon-grid">
    <CouponCard v-for="coupon in coupons" :key="coupon.couponId" :coupon="coupon" :dimmed="coupon.isReceived" :disabled="claimingId !== null" @claim="claim" />
  </div>
</template>

<script setup>
import { ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { http } from '@/api/http'
import CouponCard from '@/components/modules/mkt/CouponCard.vue'
import { useCouponClaim } from '@/composables/useCouponClaim'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const route = useRoute()
const coupons = ref([])
const state = ref('loading')
const { claimingId, claim } = useCouponClaim()

async function load() {
  state.value = 'loading'
  try {
    const { data } = await http.get('/mkt/coupon')
    coupons.value = data.data
    state.value = 'ready'
  } catch (err) {
    console.error('優惠券讀取失敗', err)
    state.value = 'error'
  }
}

watch(
  () => auth.isAuthenticated,
  (isLogin) => {
    coupons.value = []
    if (isLogin) load()
  },
  { immediate: true },
)
</script>

<style scoped>
.coupon-grid {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: 16px;
  margin-top: 16px;
}
@media (max-width: 768px) {
  .coupon-grid {
    grid-template-columns: 1fr;
  }
}
</style>
