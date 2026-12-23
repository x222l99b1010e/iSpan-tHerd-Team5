import { http } from '@/api/http'

/** 結帳可以選的配送方式與運費：{ freeShippingThreshold, options: [{ logisticsId, logisticsName, shippingMethod, rates }] } */
export const getShippingInfo = async () => (await http.get('/sup/logistics')).data.data
