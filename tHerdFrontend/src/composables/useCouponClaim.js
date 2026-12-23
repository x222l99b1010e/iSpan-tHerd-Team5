import { ref } from 'vue'
import { http } from '@/api/http'
import { error, success } from '@/utils/sweetalert'

/** 領取一張優惠券。領到之後把這張券標成已領取 */
export function useCouponClaim() {
  const claimingId = ref(null)

  async function claim(coupon) {
    if (claimingId.value !== null) return
    claimingId.value = coupon.couponId
    try {
      await http.post(`/mkt/coupon/${coupon.couponId}/claim`)
      coupon.isReceived = true
      success(`「${coupon.couponName}」已放進您的優惠券`, '領取成功')
    } catch (err) {
      error(err.response?.data?.message || '領取失敗，請稍後再試', '沒有領到')
    } finally {
      claimingId.value = null
    }
  }

  return { claimingId, claim }
}
