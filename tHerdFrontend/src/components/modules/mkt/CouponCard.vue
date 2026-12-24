<!-- 一張優惠券。右側按鈕可以用插槽換掉，沒有給就是「領取」 -->
<template>
  <div class="ticket-coupon" :class="{ received: dimmed }">
    <div class="ticket-info">
      <h3 class="h5 fw-bold mb-1">{{ coupon.couponName }}</h3>
      <p class="mb-1 text-muted">{{ coupon.couponCode }}</p>
      <small class="text-secondary">
        <span class="d-block">{{ coupon.threshold > 0 ? `滿 ${formatPrice(coupon.threshold)} 可以使用` : '沒有消費門檻' }}</span>
        <span class="d-block"><slot name="period">{{ period }}</slot></span>
      </small>
    </div>

    <div class="ticket-price" :style="{ backgroundColor: color.back, color: color.text }">
      <div class="amount">{{ coupon.discountAmount > 0 ? formatPrice(coupon.discountAmount) : percentText }}</div>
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
import { formatDateTime } from '@/utils/dateFormat'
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

/** 折掉 15% 是 85 折，折掉 20% 是 8 折 */
const percentText = computed(() => {
  const left = 100 - props.coupon.discountPercent
  return left > 0 ? `${String(left).replace(/0$/, '')} 折` : '全額折抵'
})

const COLORS = [
  [/生日|節慶|聖誕/, 'rgb(178, 34, 34)'],
  [/新客|首購/, 'rgb(242, 140, 40)', 'black'],
  [/免運|運費/, 'rgb(242, 201, 76)', 'black'],
  [/中秋|專屬/, 'rgb(123, 92, 168)'],
  [/限時|活動/, 'rgb(27, 42, 73)'],
]
const color = computed(() => {
  const [, back = 'rgb(0, 112, 131)', text = 'white'] = COLORS.find(([words]) => words.test(props.coupon.couponName)) ?? []
  return { back, text }
})
</script>

<style scoped>
.ticket-coupon {
  display: flex;
  justify-content: space-between;
  align-items: stretch;
  background: #fff;
  border-radius: 16px;
  position: relative;
  box-shadow: 0 2px 10px rgba(0,0,0,0.08);
  overflow: hidden;
  transition: transform 0.2s, box-shadow 0.2s;
}

.ticket-coupon:hover {
  transform: scale(1.02);
  box-shadow: 0 4px 16px rgba(0,0,0,0.12);
}

.ticket-coupon.received {
  opacity: 0.6;
  filter: grayscale(0.6);
}

.ticket-info {
  flex: 1;
  min-width: 0;
  overflow-wrap: anywhere;
  padding: 16px 20px;
  border-right: 2px dashed #ccc;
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

.use-btn {
  background: white;
  color: rgb(0, 0, 0);
  border: none;
  border-radius: 8px;
  padding: 6px 12px;
  font-weight: bold;
  cursor: pointer;
  transition: all 0.2s;
}

.use-btn:hover:enabled {
  background: #e6f7f9;
}

.use-btn:disabled {
  background: #ccc;
  color: #666;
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
  background: white;
  border-radius: 50%;
  transform: translateY(-50%);
}

.ticket-coupon::before { left: -10px; }
.ticket-coupon::after { right: -10px; }

@media (max-width: 768px) {
  .ticket-coupon {
    flex-direction: column;
    align-items: stretch;
  }

  .ticket-info {
    border-right: none;
    border-bottom: 2px dashed #ccc;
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

  .use-btn {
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
