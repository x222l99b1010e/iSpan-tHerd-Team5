<!-- 商品卡片，整張可以點進商品頁。compact 是小卡，不顯示收藏與按讚數 -->
<template>
  <article class="product-card d-flex flex-column" :class="{ compact }">
    <ProductBadge v-if="product.badgeName" :badge="product.badgeName" />

    <div class="product-image">
      <img :src="productImage(product.imageUrl)" alt="" loading="lazy" @error="useDefaultImage" />
      <!-- 主要規格目前不能買時，請客人到商品頁選其他規格 -->
      <router-link v-if="!product.mainSkuId" :to="productLink" class="btn cart-btn fw-bold">選擇規格</router-link>
      <button v-else type="button" class="btn cart-btn fw-bold" :disabled="adding" @click="add">加入購物車</button>
    </div>

    <div class="product-info flex-grow-1 d-flex flex-column justify-content-between">
      <p class="brand-name mb-1">{{ product.brandName }}</p>
      <router-link :to="productLink" class="product-name stretched-link mb-1">{{ product.productName }}</router-link>

      <div class="d-flex align-items-center justify-content-center gap-1 mb-1">
        <StarRating :rating="product.avgRating" />
        <span class="reviews text-primary" :aria-label="`${product.reviewCount} 則評價`">{{ product.reviewCount }}</span>
      </div>

      <div>
        <span class="current-price">{{ formatPrice(product.billingPrice) }}</span>
        <span v-if="product.listPrice > product.billingPrice" class="original-price">{{ formatPrice(product.listPrice) }}</span>
      </div>

      <div v-if="!compact" class="d-flex justify-content-center gap-3 mt-1 text-muted small">
        <span :aria-label="`${product.favoriteCount} 人收藏`"><i class="bi bi-heart-fill text-danger me-1"></i>{{ product.favoriteCount }}</span>
        <span :aria-label="`${product.likeCount} 人按讚`"><i class="bi bi-hand-thumbs-up-fill text-primary me-1"></i>{{ product.likeCount }}</span>
      </div>
    </div>
  </article>
</template>

<script setup>
import { computed, ref } from 'vue'
import ProductBadge from '@/components/modules/prod/card/ProductBadge.vue'
import StarRating from '@/components/modules/prod/common/StarRating.vue'
import { useAddToCart } from '@/composables/modules/prod/useAddToCart'
import { formatPrice, productImage, useDefaultImage } from '@/utils/productUtils'

const props = defineProps({
  product: { type: Object, required: true },
  compact: { type: Boolean, default: false },
})

const productLink = computed(() => ({ name: 'product-detail', params: { id: props.product.productId } }))

const addToCart = useAddToCart()
const adding = ref(false)
async function add() {
  adding.value = true
  await addToCart(props.product.mainSkuId, props.product.productName)
  adding.value = false
}
</script>

<style scoped>
.product-card {
  position: relative;
  width: 100%;
  max-width: 300px;
  height: 100%;
  min-height: 460px;
  background: #fff;
  border: 1px solid #eee;
  border-radius: 0.5rem;
  overflow: hidden;
  transition:
    box-shadow 0.3s ease,
    transform 0.2s;
}
.product-card.compact {
  min-height: 350px;
}
.product-card:hover {
  box-shadow: 0 5px 15px rgba(0, 0, 0, 0.15);
  transform: translateY(-3px);
}

.product-image {
  position: relative;
  aspect-ratio: 1 / 1;
  display: flex;
  align-items: center;
  justify-content: center;
}
.product-image img {
  width: 85%;
  height: 85%;
  object-fit: contain;
  transition: transform 0.3s ease;
}
.compact .product-image img {
  width: 75%;
  height: 75%;
}
.product-card:hover .product-image img {
  transform: scale(1.05);
}

/* 疊在整張卡片的連結上面，才點得到 */
.cart-btn {
  position: absolute;
  z-index: 2;
  bottom: 10px;
  left: 20%;
  width: 60%;
  padding: 0.4rem 0;
  font-size: 0.85rem;
  color: #212529;
  background-color: #f68b1e;
  border: none;
  border-radius: 4px;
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
  padding: 0.5rem 0.75rem;
  text-align: center;
}
.brand-name {
  font-size: 0.75rem;
  color: #666;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.product-name {
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  min-height: 2.4rem;
  font-size: 0.85rem;
  line-height: 1.2rem;
  color: #333;
  text-decoration: none;
  overflow: hidden;
}
.reviews {
  font-size: 0.8rem;
}
.current-price {
  font-weight: bold;
  color: #d32f2f;
  margin-right: 0.4rem;
}
.original-price {
  font-size: 0.85rem;
  color: #767676;
  text-decoration: line-through;
}
</style>
