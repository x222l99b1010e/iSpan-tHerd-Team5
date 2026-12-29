<!-- 商品卡片，整張可以點進商品頁。compact 是小卡，不顯示收藏與按讚數 -->
<template>
  <article class="panel panel-link product-card d-flex flex-column" :class="{ compact }">
    <ProductBadge v-if="product.badgeName" class="badge-corner" :badge="product.badge" :name="product.badgeName" />

    <div class="product-image" :class="{ 'sold-out': product.isSoldOut }">
      <img :src="productImage(product.imageUrl)" alt="" loading="lazy" @error="useDefaultImage" />
      <span v-if="product.isSoldOut" class="sold-out-text">已售完</span>
      <!-- 有好幾種規格可以買，或主要規格不能買時，請客人到商品頁選 -->
      <router-link v-else-if="!product.mainSkuId" :to="productLink" class="btn btn-cart cart-btn" :aria-label="`選擇規格：${product.productName}`">選擇規格</router-link>
      <button
        v-else
        type="button"
        class="btn btn-cart cart-btn"
        :aria-label="`加入購物車：${product.productName}`"
        :disabled="adding"
        @click="addToCart(product.mainSkuId, product.productName)"
      >
        加入購物車
      </button>
    </div>

    <div class="product-info flex-grow-1 d-flex flex-column justify-content-between">
      <p class="brand-name mb-1">{{ product.brandName }}</p>
      <router-link :to="productLink" class="product-name stretched-link mb-1">{{ product.productName }}</router-link>

      <div class="d-flex align-items-center gap-1 mb-1">
        <StarRating :rating="product.avgRating" />
        <span class="reviews number text-primary" :aria-label="`${product.reviewCount} 則評價`">{{ product.reviewCount }}</span>
      </div>

      <div class="number">
        <span class="current-price">{{ formatPrice(product.billingPrice) }}</span>
        <span v-if="product.listPrice > product.billingPrice" class="original-price">{{ formatPrice(product.listPrice) }}</span>
      </div>

      <BrandPriceNote :rate="product.brandDiscountRate" :price="product.discountedPrice" />
      <div v-if="!compact" class="d-flex gap-3 mt-1 text-muted small number">
        <span :aria-label="`${product.favoriteCount} 人收藏`"><i class="bi bi-heart-fill text-danger me-1"></i>{{ product.favoriteCount }}</span>
        <span :aria-label="`${product.likeCount} 人按讚`"><i class="bi bi-hand-thumbs-up-fill text-primary me-1"></i>{{ product.likeCount }}</span>
      </div>
    </div>
  </article>
</template>

<script setup>
import { computed } from 'vue'
import ProductBadge from '@/components/modules/prod/card/ProductBadge.vue'
import BrandPriceNote from '@/components/modules/prod/common/BrandPriceNote.vue'
import StarRating from '@/components/modules/prod/common/StarRating.vue'
import { useAddToCart } from '@/composables/modules/prod/useAddToCart'
import { formatPrice, productImage, useDefaultImage } from '@/utils/productUtils'

const props = defineProps({
  product: { type: Object, required: true },
  compact: { type: Boolean, default: false },
})

const productLink = computed(() => ({ name: 'product-detail', params: { id: props.product.productId } }))

const { adding, addToCart } = useAddToCart()
</script>

<style scoped>
.product-card {
  position: relative;
  isolation: isolate;
  width: 100%;
  height: 100%;
  overflow: hidden;
}

.badge-corner {
  position: absolute;
  z-index: 1;
  top: 10px;
  right: 10px;
}

.product-image {
  position: relative;
  aspect-ratio: 1 / 1;
  display: flex;
  align-items: center;
  justify-content: center;
  background: var(--cell-gradient);
  border-bottom: 1px solid var(--hair);
}
/* 商品圖的白底融進漸層裡 */
.product-image img {
  width: 85%;
  height: 85%;
  object-fit: contain;
  mix-blend-mode: multiply;
  transition: transform 0.3s ease;
}
.compact .product-image img {
  width: 75%;
  height: 75%;
}
.product-card:hover .product-image img {
  transform: scale(1.05);
}

.sold-out img {
  opacity: 0.5;
}
.sold-out-text {
  position: absolute;
  bottom: 10px;
  padding: 0.25rem 1rem;
  border-radius: 999px;
  font-size: 0.9rem;
  font-weight: 600;
  color: #fff;
  background: #5c676b;
}

/* 疊在整張卡片的連結上面，才點得到 */
.cart-btn {
  position: absolute;
  z-index: 2;
  right: 1rem;
  bottom: 10px;
  left: 1rem;
  padding: 0.45rem 0;
  font-size: 0.9rem;
  opacity: 0;
  transition: opacity 0.3s ease;
}
.product-card:hover .cart-btn,
.cart-btn:focus-visible {
  opacity: 1;
}
/* 觸控螢幕沒有滑鼠移入，按鈕一直顯示 */
@media (hover: none) {
  .cart-btn {
    opacity: 1;
  }
}

.product-info {
  padding: 0.85rem 1rem 1rem;
}
.brand-name {
  font-size: 0.8rem;
  font-weight: 600;
  color: #3f717a;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.product-name {
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  min-height: 2.7rem;
  font-size: 0.925rem;
  line-height: 1.35rem;
  color: var(--bs-body-color);
  text-decoration: none;
  overflow: hidden;
}
.reviews {
  font-size: 0.875rem;
}
.current-price {
  margin-right: 0.4rem;
  font-size: 1.5rem;
  font-weight: 700;
  line-height: 1.2;
  color: #d32f2f;
}
.original-price {
  font-size: 0.95rem;
  color: #6a7376;
  text-decoration: line-through;
}

@media (max-width: 575.98px) {
  .product-info {
    padding: 0.7rem;
  }
  .current-price {
    font-size: 1.25rem;
  }
}
</style>
