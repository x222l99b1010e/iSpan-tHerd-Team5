import { formatPrice } from '@/utils/productUtils'

/** 折多少：NT$ 200。百分比的券折掉 15% 是 85 折，折掉 20% 是 8 折 */
export function couponDiscount({ discountAmount, discountPercent }) {
  if (discountAmount > 0) return formatPrice(discountAmount)
  const left = 100 - discountPercent
  return left > 0 ? `${String(left).replace(/0$/, '')} 折` : '全額折抵'
}
