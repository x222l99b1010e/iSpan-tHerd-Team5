<!-- 商品卡片清單與分頁。查詢由外層負責，換頁時觸發 page-change；換頁後路由會捲回 data-paged-list 的開頭 -->
<template>
  <section class="py-4" data-paged-list>
    <div v-if="errorText" class="text-center py-5">
      <p class="text-danger mb-3">{{ errorText }}</p>
      <button type="button" class="btn btn-primary" @click="$emit('retry')">重新載入</button>
    </div>
    <div v-else-if="products.length" class="row g-3 g-md-4" :class="{ 'opacity-50': loading }">
      <div v-for="product in products" :key="product.productId" class="col-6 col-md-4 col-xl-3 d-flex justify-content-center">
        <ProductCard :product="product" />
      </div>
    </div>
    <div v-else class="text-center text-muted py-5 fs-5">{{ loading ? '載入中…' : emptyText }}</div>

    <PagerBar v-if="!errorText" :page="page" :page-size="pageSize" :total="total" :disabled="loading" @change="$emit('page-change', $event)" />
  </section>
</template>

<script setup>
import ProductCard from '@/components/modules/prod/card/ProductCard.vue'
import PagerBar from '@/components/ui/PagerBar.vue'

defineProps({
  products: { type: Array, required: true },
  total: { type: Number, default: 0 },
  page: { type: Number, default: 1 },
  pageSize: { type: Number, default: 40 },
  loading: { type: Boolean, default: false },
  errorText: { type: String, default: '' },
  emptyText: { type: String, default: '查無相關商品' },
})
defineEmits(['page-change', 'retry'])
</script>
