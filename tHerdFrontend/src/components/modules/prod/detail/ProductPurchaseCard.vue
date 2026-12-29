<!-- 價格、數量、加入購物車、收藏與按讚 -->
<template>
  <div class="purchase-card">
    <div class="card overflow-hidden">
      <div class="price-display p-3 border-bottom">
        <template v-if="sku">
          <div class="d-flex align-items-baseline flex-wrap gap-2">
            <span class="price number text-danger">{{ formatPrice(sku.billingPrice) }}</span>
            <span class="small text-muted">/ 件</span>
            <span v-if="percent" class="badge bg-danger">省 {{ percent }}%</span>
          </div>
          <div v-if="percent" class="text-muted text-decoration-line-through number">{{ formatPrice(sku.listPrice) }}</div>
          <BrandPriceNote class="mt-1" :rate="brandRate" :price="sku.discountedPrice" />
        </template>
        <span v-else class="fw-bold text-muted">暫停販售</span>
      </div>

      <div class="p-3">
        <label for="purchase-qty" class="form-label fw-semibold">數量</label>
        <QuantityInput id="purchase-qty" v-model="qty" :max="maxQty" :disabled="!canBuy" class="mb-3" />
        <button type="button" class="btn btn-cart btn-lg w-100" :disabled="!canBuy || adding" @click="emit('add-to-cart', qty)">
          <i class="bi bi-cart-plus me-2"></i>{{ canBuy ? '加入購物車' : sku ? '已售完' : '目前無法購買' }}
        </button>
      </div>
    </div>

    <div class="d-flex gap-2 mt-3">
      <button type="button" class="btn btn-outline-secondary react-btn" :disabled="busy" :aria-pressed="!!reactions?.isFavorited" @click="$emit('favorite')">
        <i class="bi" :class="reactions?.isFavorited ? 'bi-heart-fill text-danger' : 'bi-heart'"></i>
        {{ reactions?.isFavorited ? '已收藏' : '收藏' }}
        <small v-if="reactions">({{ reactions.favoriteCount }})</small>
      </button>
      <button type="button" class="btn btn-outline-primary react-btn" :disabled="busy" :aria-pressed="!!reactions?.isLiked" @click="$emit('like')">
        <i class="bi" :class="reactions?.isLiked ? 'bi-hand-thumbs-up-fill' : 'bi-hand-thumbs-up'"></i>
        {{ reactions?.isLiked ? '已按讚' : '按讚' }}
        <small v-if="reactions">({{ reactions.likeCount }})</small>
      </button>
    </div>
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import BrandPriceNote from '@/components/modules/prod/common/BrandPriceNote.vue'
import QuantityInput from '@/components/ui/QuantityInput.vue'
import { MAX_QTY_PER_ITEM } from '@/constants/cart'
import { discountPercent, formatPrice } from '@/utils/productUtils'

const props = defineProps({
  /** 沒有能賣的規格時是 null */
  sku: { type: Object, default: null },
  /** 進行中的品牌折扣，沒有是 null */
  brandRate: { type: Number, default: null },
  /** 還沒讀到時是 null，不顯示數字 */
  reactions: { type: Object, default: null },
  busy: { type: Boolean, default: false },
  /** 加入購物車送出中 */
  adding: { type: Boolean, default: false },
})
const emit = defineEmits(['add-to-cart', 'favorite', 'like'])

const percent = computed(() => (props.sku ? discountPercent(props.sku.billingPrice, props.sku.listPrice) : 0))
const maxQty = computed(() => Math.min(MAX_QTY_PER_ITEM, props.sku?.stockQty ?? 0))
const canBuy = computed(() => maxQty.value > 0)

const qty = ref(1)
// 換到庫存比較少的規格時，數量不能超過
watch(maxQty, (max) => (qty.value = Math.max(1, Math.min(qty.value, max))))
</script>

<style scoped>
.purchase-card {
  position: sticky;
  top: calc(var(--header-height) + 24px);
}
.price-display {
  background: var(--cell-gradient);
}
.price {
  font-size: 1.9rem;
  font-weight: 700;
  line-height: 1.1;
}

.react-btn {
  flex: 1;
  height: 48px;
  padding: 0 0.5rem;
  white-space: nowrap;
}
</style>
