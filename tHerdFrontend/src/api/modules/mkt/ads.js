import { http } from '@/api/http'

/**
 * 現在要顯示的廣告：[{ id, title, description, buttonText, imageUrl, link }]
 * @param {'Carousel' | 'Popup' | 'Marquee'} type
 */
export const getAds = async (type) => (await http.get('/mkt/ads', { params: { type } })).data.data
