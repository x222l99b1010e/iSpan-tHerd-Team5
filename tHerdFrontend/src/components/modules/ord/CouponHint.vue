<!-- 優惠券提示：可以馬上用、再買一點就能用、再買一點可以換更好的券 -->
<template>
  <div class="coupon-hint mb-4" :class="`hint-${kind}`">
    <div class="d-flex align-items-center mb-2">
      <i class="bi me-2 hint-icon" :class="icon"></i>
      <div class="flex-grow-1">
        <div class="hint-text">
          <template v-if="kind === 'available'">
            <strong>{{ currentDiscount > 0 ? '有折更多的優惠券' : '您可以使用這張優惠券' }}</strong>
          </template>
          <template v-else>
            再買 <strong class="amount-highlight">{{ formatPrice(offer.gap) }}</strong>
            {{ kind === 'better' ? '可以改用折更多的券' : '即可使用' }}
          </template>
        </div>
        <div class="coupon-tag mt-1">
          <i class="bi bi-gift-fill"></i> {{ offer.couponName }}
          <span class="discount-badge">折 {{ formatPrice(offer.discountAmount) }}</span>
        </div>
        <div v-if="currentDiscount > 0" class="savings-info mt-1">
          <i class="bi bi-piggy-bank-fill"></i>
          可多省 {{ formatPrice(offer.discountAmount - currentDiscount) }}
        </div>
      </div>
    </div>

    <ProgressBar
      v-if="kind !== 'available'"
      :value="subtotal"
      :max="offer.threshold"
      :color="kind === 'better' ? 'orange' : 'teal'"
    />
    <button
      v-else
      type="button"
      class="btn btn-success w-100 btn-sm mt-2 pulse-button"
      :disabled="disabled"
      @click="$emit('use', offer.couponCode)"
    >
      <i class="bi bi-check-circle-fill me-1"></i>
      {{ currentDiscount > 0 ? '改用這張' : '使用這張優惠券' }}
    </button>

    <div v-if="offer.threshold > 0" class="threshold-info mt-2">
      <i class="bi bi-info-circle-fill"></i>
      門檻 {{ formatPrice(offer.threshold) }}
      <span class="ms-2 current-amount">（目前 {{ formatPrice(subtotal) }}）</span>
    </div>
  </div>
</template>

<script setup>
import { computed } from 'vue'
import ProgressBar from '@/components/modules/ord/ProgressBar.vue'
import { formatPrice } from '@/utils/productUtils'

const props = defineProps({
  offer: { type: Object, required: true },
  subtotal: { type: Number, required: true },
  currentDiscount: { type: Number, default: 0 },
  disabled: { type: Boolean, default: false },
})
defineEmits(['use'])

const kind = computed(() => {
  if (props.offer.gap === 0) return 'available'
  return props.currentDiscount > 0 ? 'better' : 'nearly'
})
const icon = computed(
  () => ({ available: 'bi-gift-fill', better: 'bi-star-fill', nearly: 'bi-lightbulb-fill' })[kind.value],
)
</script>

<style scoped>
.coupon-hint {
  --hint: 0, 112, 131;
  --hint-tag: linear-gradient(135deg, var(--main-color), rgb(0, 147, 171));
  background: rgba(var(--hint), 0.08);
  border: 2px solid rgba(var(--hint), 0.35);
  border-radius: var(--radius);
  padding: 16px;
  box-shadow: 0 2px 8px rgba(var(--hint), 0.15);
  transition: all 0.3s ease;
}
.coupon-hint:hover {
  border-color: rgba(var(--hint), 0.6);
  box-shadow: 0 4px 12px rgba(var(--hint), 0.25);
}
.hint-available {
  --hint: 40, 167, 69;
  --hint-tag: #1e7e34;
}
.hint-better {
  --hint: 255, 152, 0;
  --hint-tag: linear-gradient(135deg, #e07b00, #c65f00);
}
.hint-icon {
  color: rgb(var(--hint));
  font-size: 1.4rem;
}
.hint-text {
  color: var(--bs-secondary-color);
  font-weight: 500;
}
.amount-highlight {
  color: var(--main-color);
  font-weight: 700;
  font-size: 1.15em;
}
.coupon-tag {
  display: inline-block;
  background: var(--hint-tag);
  color: #fff;
  padding: 5px 14px;
  border-radius: var(--radius);
  font-size: 0.9rem;
  font-weight: 700;
}
.discount-badge {
  display: inline-block;
  background: rgba(255, 255, 255, 0.25);
  padding: 3px 10px;
  border-radius: var(--radius);
  margin-left: 6px;
}
.savings-info {
  font-size: 0.85rem;
  color: #1e7e34;
  font-weight: 600;
}
.threshold-info {
  font-size: 0.9rem;
  color: var(--bs-secondary-color);
}
.threshold-info i {
  margin-right: 6px;
  color: rgb(var(--hint));
}
.current-amount {
  color: var(--bs-secondary-color);
  font-weight: 600;
}
.pulse-button:not(:disabled) {
  animation: pulse-button 2s infinite;
}
@keyframes pulse-button {
  0%,
  100% {
    box-shadow: 0 0 0 0 rgba(40, 167, 69, 0.7);
  }
  50% {
    box-shadow: 0 0 0 10px rgba(40, 167, 69, 0);
  }
}
@media (prefers-reduced-motion: reduce) {
  .pulse-button:not(:disabled) {
    animation: none;
  }
}
@media (max-width: 576px) {
  .coupon-hint {
    font-size: 0.9rem;
    padding: 12px;
  }
  .coupon-tag {
    display: block;
    text-align: center;
  }
}
</style>
