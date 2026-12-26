import { ref } from 'vue'
import { getShippingInfo } from '@/api/modules/sup/logistics'

/** 整個網站共用，只讀一次 */
const summary = ref(null)
let request

/** 頁首與頁尾用的運費資訊：{ freeShippingThreshold, methods }。讀不到時是 null */
export function useShippingSummary() {
  request ??= getShippingInfo().then(
    ({ freeShippingThreshold, options }) => (summary.value = { freeShippingThreshold, methods: [...new Set(options.map((option) => option.shippingMethod))] }),
    () => (request = undefined),
  )
  return summary
}
