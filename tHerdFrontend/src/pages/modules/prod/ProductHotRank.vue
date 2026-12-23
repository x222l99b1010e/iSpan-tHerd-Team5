<!-- 暢銷排名：依已付款訂單的件數，先比近一年，一樣多再比全部 -->
<template>
  <div class="container py-5">
    <h1 class="h2 fw-bold mb-4 text-center">暢銷排名</h1>

    <div v-if="failText" class="text-center py-5">
      <p class="text-danger mb-3">{{ failText }}</p>
      <button type="button" class="btn main-color-green" @click="load">重新載入</button>
    </div>
    <p v-else-if="!products.length" class="text-center text-muted py-5">{{ loading ? '載入中…' : '目前沒有暢銷商品' }}</p>

    <ol v-else class="rank-list" :style="{ '--rows': Math.ceil(products.length / 2) }">
      <li v-for="(item, index) in products" :key="item.productId" class="rank-item d-flex align-items-center p-3 border rounded-3 shadow-sm bg-white">
        <span class="rank-number me-3">{{ index + 1 }}</span>
        <img :src="productImage(item.imageUrl)" alt="" class="rank-img me-3" loading="lazy" @error="useDefaultImage" />
        <div class="flex-grow-1">
          <router-link :to="{ name: 'product-detail', params: { id: item.productId } }" class="fw-semibold text-decoration-none text-dark stretched-link">
            {{ item.productName }}
          </router-link>
          <div class="small text-muted"><i class="bi bi-star-fill text-warning" role="img" aria-label="平均"></i> {{ item.avgRating.toFixed(1) }}（{{ item.reviewCount }} 則評價）</div>
          <div class="fw-bold text-danger">{{ formatPrice(item.billingPrice) }}</div>
        </div>
      </li>
    </ol>
  </div>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import { errorText } from '@/api/http'
import { searchProducts } from '@/api/modules/prod/products'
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
  transition: transform 0.2s ease;
}
.rank-item:hover {
  transform: translateY(-2px);
}
.rank-number {
  width: 40px;
  font-size: 1.8rem;
  font-weight: 700;
  color: #6a1b9a;
  text-align: center;
}
.rank-img {
  width: 60px;
  height: 60px;
  object-fit: contain;
}
</style>
