<!-- 商品名稱、評分、庫存與規格選擇 -->
<template>
  <div class="panel product-info">
    <div v-if="promotion" class="brand-promo-marquee">
      <div class="promo-track">
        <!-- 兩份一樣的內容接在一起，捲動才不會斷 -->
        <div v-for="copy in 2" :key="copy" class="promo-content" :aria-hidden="copy === 2">
          <i class="bi bi-megaphone-fill text-success me-2"></i>
          <strong class="me-2">{{ promotion.title }}</strong>
          <span>{{ promotion.period }}</span>
          <span class="ms-3 text-danger fw-bold"><i class="bi bi-alarm me-1"></i>{{ promotion.left }}</span>
        </div>
      </div>
    </div>

    <ProductBadge v-if="product.badgeName" class="mb-3" :badge="product.badge" :name="product.badgeName" />

    <h1 class="product-title">{{ product.productName }}</h1>
    <p class="text-muted mb-2">
      由
      <router-link v-if="product.isBrandActive" :to="toBrandSlug(product.brandName, product.brandId)">{{ product.brandName }}</router-link>
      <template v-else>{{ product.brandName }}</template>
    </p>

    <div class="d-flex align-items-center gap-2 mb-3">
      <span class="fw-semibold">{{ product.avgRating }}</span>
      <StarRating :rating="product.avgRating" />
      <button type="button" class="btn btn-link p-0" @click="$emit('show-reviews')">{{ product.reviewCount }} 則評價</button>
    </div>

    <div class="mb-3">
      <span v-if="!sku" class="badge bg-danger">目前沒有可以購買的規格</span>
      <span v-else-if="sku.stockQty > LOW_STOCK" class="badge bg-success">庫存 {{ sku.stockQty }} 件</span>
      <span v-else-if="sku.stockQty > 0" class="badge bg-warning text-dark">庫存緊張：僅剩 {{ sku.stockQty }} 件</span>
      <span v-else class="badge bg-danger">已售完</span>
    </div>

    <fieldset v-if="product.skus.length" class="mb-4">
      <legend class="fs-6 fw-bold">規格：{{ sku?.optionName }}</legend>
      <div class="spec-options">
        <button
          v-for="item in product.skus"
          :key="item.skuId"
          type="button"
          class="spec-button"
          :class="{ active: item.skuId === sku?.skuId }"
          :aria-pressed="item.skuId === sku?.skuId"
          :disabled="item.stockQty <= 0"
          @click="sku = item"
        >
          <span v-if="item.optionName" class="spec-name">{{ item.optionName }}</span>
          <span class="spec-price">
            <span v-if="item.listPrice > item.billingPrice" class="old">{{ formatPrice(item.listPrice) }}</span>
            <span class="now" :class="{ sale: item.listPrice > item.billingPrice }">{{ formatPrice(item.billingPrice) }}</span>
            <span v-if="item.stockQty <= 0" class="old text-decoration-none">已售完</span>
          </span>
        </button>
      </div>
    </fieldset>

    <ul class="list-unstyled small mb-4">
      <li v-if="product.weight"><strong>包裝重量：</strong>約 {{ product.weight }} 公克</li>
      <li><strong>商品編號：</strong>{{ product.productId }}</li>
      <li v-if="product.productCode"><strong>產品代碼：</strong>{{ product.productCode }}</li>
    </ul>
  </div>
</template>

<script setup>
import { computed } from 'vue'
import ProductBadge from '@/components/modules/prod/card/ProductBadge.vue'
import StarRating from '@/components/modules/prod/common/StarRating.vue'
import { formatDate } from '@/utils/dateFormat'
import { foldText, formatPrice } from '@/utils/productUtils'
import { toBrandSlug } from '@/utils/supSlugify'

/** 剩這個數量以下就提醒庫存緊張 */
const LOW_STOCK = 20
const DAY = 24 * 60 * 60 * 1000

const props = defineProps({ product: { type: Object, required: true } })
defineEmits(['show-reviews'])

/** 選中的規格，沒有能賣的規格時是 null */
const sku = defineModel('sku', { type: Object, default: null })

/** 進行中的品牌折扣，日期由後端判斷；結束日當天還算 */
const promotion = computed(() => {
  const { brandName, brandDiscountRate: rate, brandDiscountStart: start, brandDiscountEnd: end } = props.product
  if (!rate) return null
  const days = Math.round((new Date(`${end}T00:00`) - new Date().setHours(0, 0, 0, 0)) / DAY)
  return {
    title: `${brandName} 全館 ${foldText(rate)}優惠`,
    period: `活動期間：${formatDate(start)}～${formatDate(end)}`,
    left: days > 0 ? `剩 ${days} 天` : '今天是最後一天',
  }
})
</script>

<style scoped>
.product-info {
  padding: 1.5rem;
}
.product-title {
  font-size: 1.5rem;
  font-weight: 600;
  color: var(--bs-body-color);
  line-height: 1.4;
  overflow-wrap: anywhere;
}

.spec-options {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(120px, 1fr));
  gap: 10px;
}
.spec-button {
  display: flex;
  flex-direction: column;
  padding: 0;
  border: 2px solid #e3bf55;
  border-radius: var(--radius);
  background: #ffedb8;
  overflow: hidden;
  transition: all 0.3s ease;
}
.spec-button:hover:not(:disabled) {
  border-color: #c98a06;
}
.spec-button.active {
  border-color: #c98a06;
  box-shadow: 0 0 0 3px rgba(201, 138, 6, 0.3);
}
.spec-button:disabled {
  background-color: var(--pale);
  opacity: 0.6;
  cursor: not-allowed;
}
.spec-name {
  flex: 1;
  padding: 8px 4px;
  font-size: 0.9rem;
  font-weight: 600;
  color: var(--bs-body-color);
  background-color: #ffe08a;
}
.spec-price {
  display: flex;
  flex-direction: column;
  padding: 6px 4px;
}
.old {
  font-size: 0.75rem;
  color: var(--bs-secondary-color);
  text-decoration: line-through;
}
.now {
  font-weight: 600;
  color: var(--bs-body-color);
}
.now.sale {
  font-weight: 700;
  color: #b71c1c;
}

.brand-promo-marquee {
  height: 30px;
  margin-bottom: 1rem;
  background: #e9f8ec;
  border-left: 5px solid #28a745;
  overflow: hidden;
}
.promo-track {
  display: flex;
  width: max-content;
  animation: marquee 12s linear infinite;
}
.promo-content {
  display: flex;
  align-items: center;
  height: 30px;
  padding-right: 4rem;
  white-space: nowrap;
  color: #155724;
  font-size: 0.95rem;
}
.brand-promo-marquee:hover .promo-track {
  animation-play-state: paused;
}
@keyframes marquee {
  to {
    transform: translateX(-50%);
  }
}
@media (prefers-reduced-motion: reduce) {
  .brand-promo-marquee,
  .promo-content {
    height: auto;
  }
  .promo-track {
    width: auto;
    animation: none;
  }
  .promo-content {
    flex-wrap: wrap;
    padding: 4px 0.5rem;
    white-space: normal;
  }
  .promo-content + .promo-content {
    display: none;
  }
}
@media (max-width: 767.98px) {
  .product-info {
    padding: 16px;
  }
}
</style>
