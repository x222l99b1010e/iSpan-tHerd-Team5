<!-- 一張優惠券。右側按鈕可以用插槽換掉，沒有給就是「領取」 -->
<template>
  <div class="panel ticket-coupon" :class="{ received: dimmed }">
    <div class="ticket-info">
      <h3 class="h5 fw-bold mb-1">{{ coupon.couponName }}</h3>
      <p class="mb-1 text-muted">{{ coupon.couponCode }}</p>
      <small class="text-secondary">
        <span v-if="coupon.rankNames?.length" class="d-block">限 {{ coupon.rankNames.join('、') }}</span>
        <span class="d-block">{{ coupon.threshold > 0 ? `滿 ${formatPrice(coupon.threshold)} 可以使用` : '沒有消費門檻' }}</span>
        <span class="d-block"><slot name="period">{{ period }}</slot></span>
      </small>
    </div>

    <div class="ticket-price" :style="{ backgroundColor: color.back, color: color.text }">
      <div class="amount number">{{ couponDiscount(coupon) }}</div>
      <slot>
        <button type="button" class="use-btn" :disabled="disabled || coupon.isReceived" @click="$emit('claim', coupon)">
          {{ coupon.isReceived ? '已領取' : '領取' }}
        </button>
      </slot>
    </div>
  </div>
</template>

<script setup>
import { computed } from 'vue'
import { MAIN_COLOR } from '@/constants/colors'
import { couponDiscount } from '@/utils/coupon'
import { formatDateTime } from '@/utils/dateFormat'
import { RANK_COLORS } from '@/utils/memberRank'
import { formatPrice } from '@/utils/productUtils'

const props = defineProps({
  coupon: { type: Object, required: true },
  dimmed: { type: Boolean, default: false },
  disabled: { type: Boolean, default: false },
})
defineEmits(['claim'])

const period = computed(() => {
  const { validHours, endDate } = props.coupon
  const end = endDate ? `領取到 ${formatDateTime(endDate)}` : ''
  const usable = validHours > 0 ? `領取後 ${durationText(validHours)}內有效` : ''
  return [end, usable].filter(Boolean).join('，') || '無期限'
})

/** 滿兩天而且是整天的，用天數顯示 */
const durationText = (hours) => (hours >= 48 && hours % 24 === 0 ? `${hours / 24} 天` : `${hours} 小時`)

const COLORS = [
  ...RANK_COLORS,
  [/生日|節慶|聖誕/, 'rgb(178, 34, 34)'],
  [/新客|首購/, 'rgb(242, 140, 40)', 'black'],
  [/免運|運費/, 'rgb(242, 201, 76)', 'black'],
  [/中秋|專屬/, 'rgb(123, 92, 168)'],
  [/限時|活動/, 'rgb(27, 42, 73)'],
]
// 不能用的券整張是灰的，文字照樣看得清楚
const DIMMED = { back: '#5c696c', text: 'white' }
const color = computed(() => {
  if (props.dimmed) return DIMMED
  const [, back = MAIN_COLOR, text = 'white'] = COLORS.find(([words]) => words.test(props.coupon.couponName)) ?? []
  return { back, text }
})
</script>

<style scoped>
.ticket-coupon {
  display: flex;
  justify-content: space-between;
  align-items: stretch;
  position: relative;
  overflow: hidden;
}

.ticket-coupon.received {
  background: #e6edef;
}

.ticket-info {
  flex: 1;
  min-width: 0;
  overflow-wrap: anywhere;
  padding: 16px 20px;
  border-right: 2px dashed var(--hair);
}

.ticket-price {
  min-width: 140px;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 12px;
}

.amount {
  font-size: 1.8rem;
  font-weight: bold;
  margin-bottom: 8px;
}

/* 券的底色有很多種，按鈕用加深的同色，每一種都看得清楚 */
.use-btn,
:slotted(.use-btn) {
  padding: 6px 16px;
  font-weight: bold;
  color: #fff;
  background: rgba(0, 0, 0, 0.58);
  border: 1px solid rgba(255, 255, 255, 0.6);
  border-radius: var(--radius);
  transition: background-color 0.2s ease;
}
.use-btn:hover:enabled,
:slotted(.use-btn:hover) {
  background: rgba(0, 0, 0, 0.78);
}
.use-btn:disabled {
  background: rgba(0, 0, 0, 0.42);
  cursor: not-allowed;
}

/* 券邊的缺口 */
.ticket-coupon::before,
.ticket-coupon::after {
  content: '';
  position: absolute;
  top: 50%;
  width: 20px;
  height: 20px;
  background: #eaf6f8;
  border: 1px solid var(--hair);
  border-radius: 50%;
  transform: translateY(-50%);
}

.ticket-coupon::before { left: -10px; }
.ticket-coupon::after { right: -10px; }

@media (max-width: 767.98px) {
  .ticket-coupon {
    flex-direction: column;
    align-items: stretch;
  }

  .ticket-info {
    border-right: none;
    border-bottom: 2px dashed var(--hair);
    padding: 12px 16px;
    text-align: center;
  }

  .ticket-price {
    width: 100%;
    padding: 16px;
  }

  .amount {
    font-size: 1.6rem;
  }

  .use-btn,
  :slotted(.use-btn) {
    margin-top: 8px;
    width: 100%;
    max-width: 280px;
  }

  .ticket-coupon::before,
  .ticket-coupon::after {
    display: none;
  }
}
</style>
