import { computed, onBeforeUnmount, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { takePayingOrderNo } from '@/utils/ecpay'

const CHECK_MS = 5_000
const MAX_CHECKS = 12

const NOTICES = {
  checking: { style: 'info', text: '正在確認付款結果，約一分鐘內會更新。已經付過款的話，請不要再付一次。' },
  paid: { style: 'success', text: '已經收到付款，謝謝您。' },
  unknown: { style: 'warning', text: '還沒有收到付款結果。已經付過款的話請不要再付一次，過幾分鐘再重新整理；沒有付款的話，可以按「去付款」。' },
}

/**
 * 從綠界回來時，付款通知常常比客人晚到。先說明正在確認，並自動重讀幾次
 * @param {() => object[]} orders 畫面上的訂單
 * @param {() => Promise<void>} reload 重讀訂單
 */
export function usePaymentResult(orders, reload) {
  const route = useRoute()
  const router = useRouter()
  const state = ref('')
  const orderNo = ref('')
  let timer = 0
  let checks = 0

  const find = () => orders().find((order) => order.orderNo === orderNo.value)

  function check() {
    const order = find()
    if (order?.paymentStatus === 'paid') state.value = 'paid'
    // 不在這一頁，或已經取消，就不等了
    else if (!order?.canPay) state.value = ''
    else if (checks++ >= MAX_CHECKS) state.value = 'unknown'
    else
      timer = setTimeout(async () => {
        await reload()
        check()
      }, CHECK_MS)
  }

  /** 訂單讀好之後呼叫 */
  function start() {
    if (route.query.from !== 'ecpay') return
    router.replace({ query: {} })
    orderNo.value = takePayingOrderNo() ?? orders().find((order) => order.canPay)?.orderNo ?? ''
    state.value = 'checking'
    check()
  }

  onBeforeUnmount(() => clearTimeout(timer))

  return {
    start,
    notice: computed(() => NOTICES[state.value] ?? null),
    /** 這張訂單正在等付款結果 */
    isChecking: (order) => state.value === 'checking' && order.orderNo === orderNo.value,
  }
}
