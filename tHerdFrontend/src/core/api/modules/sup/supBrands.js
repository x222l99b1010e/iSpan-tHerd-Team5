import { http } from '@/api/http'

/** 精選品牌。可帶 isActive、isFeatured（預設 true） */
export const getFeaturedBrands = (params = {}) => http.get('/sup/Brands/featured', { params: { isFeatured: true, ...params } })

/** A–Z 品牌清單，依品牌名稱的第一個字分組。可帶 isActive、isDiscountActive、isFeatured */
export const getGroupedBrands = (params = {}) => http.get('/sup/Brands/grouped', { params })

/** 品牌頁的橫幅、分類按鈕與說明區塊 */
export const getBrandDetail = (brandId, config = {}) => http.get(`/sup/brands/${brandId}/detail`, config)

/** 品牌頁右側的圖片。可帶 folderId、altText */
export const getBrandContentImages = (brandId, params = {}, config = {}) =>
  http.get(`/sup/brands/${brandId}/content-images`, { params, ...config })
