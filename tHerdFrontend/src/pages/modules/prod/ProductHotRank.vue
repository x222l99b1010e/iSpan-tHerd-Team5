<!-- 暢銷排名：依已付款訂單的件數，先比近一年，一樣多再比全部 -->
<template>
  <div class="container py-5">
    <h1 class="h2 mb-4 text-center page-title">暢銷排名</h1>

    <div v-if="failText" class="text-center py-5">
      <p class="text-danger mb-3">{{ failText }}</p>
      <button type="button" class="btn btn-primary" @click="load">重新載入</button>
    </div>
    <p v-else-if="!products.length" class="text-center text-muted py-5">{{ loading ? '載入中…' : '目前沒有暢銷商品' }}</p>

    <ol v-else class="rank-list" :style="{ '--rows': Math.ceil(products.length / 2) }">
      <li v-for="(item, index) in products" :key="item.productId" class="panel panel-link rank-item d-flex align-items-center p-3">
        <span class="rank-number number me-3">{{ index + 1 }}</span>
        <img :src="productImage(item.imageUrl)" alt="" class="rank-img me-3" loading="lazy" @error="useDefaultImage" />
        <div class="flex-grow-1">
          <router-link :to="{ name: 'product-detail', params: { id: item.productId } }" class="fw-semibold text-decoration-none text-dark stretched-link">
            {{ item.productName }}
          </router-link>
          <div class="small text-muted"><i class="bi bi-star-fill text-warning" role="img" aria-label="平均"></i> {{ item.avgRating.toFixed(1) }}（{{ item.reviewCount }} 則評價）</div>
          <div class="fs-5 fw-bold text-danger number">
            {{ formatPrice(item.billingPrice) }}<span v-if="item.isSoldOut" class="badge text-bg-secondary fs-6 ms-2">已售完</span>
          </div>
          <BrandPriceNote :rate="item.brandDiscountRate" :price="item.discountedPrice" />
        </div>
      </li>
    </ol>
  </div>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import { errorText } from '@/api/http'
import { searchProducts } from '@/api/modules/prod/products'
import BrandPriceNote from '@/components/modules/prod/common/BrandPriceNote.vue'
import { formatPrice, productImage, useDefaultImage } from '@/utils/productUtils'

const TOP = 20

const products = ref([])
const loading = ref(false)
const failText = ref('')

async function load() {
  loading.value = true
  failText.value = ''
  try {
    products.value = (await searchProducts({ hot: true, pageSize: TOP })).items
  } catch (err) {
    failText.value = errorText(err, '讀不到暢銷商品，請稍後再試')
  } finally {
    loading.value = false
  }
}
onMounted(load)
</script>

<style scoped>
.rank-list {
  display: grid;
  gap: 1rem 1.5rem;
  list-style: none;
  padding: 0;
  margin: 0;
}
/* 桌機分兩欄，名次由上往下排完左欄再排右欄 */
@media (min-width: 768px) {
  .rank-list {
    grid-template-columns: 1fr 1fr;
    grid-template-rows: repeat(var(--rows), auto);
    grid-auto-flow: column;
  }
}
.rank-item {
  position: relative;
}
.rank-number {
  width: 40px;
  font-size: 1.8rem;
  font-weight: 700;
  color: var(--main-color);
  text-align: center;
}
.rank-img {
  width: 60px;
  height: 60px;
  object-fit: contain;
}
</style>
