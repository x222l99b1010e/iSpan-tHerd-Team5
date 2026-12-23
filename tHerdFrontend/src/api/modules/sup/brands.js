import { http } from '@/api/http'

const BASE = '/sup/brands'
const dataOf = async (request) => (await request).data.data

/** 輪播與選單用的品牌：[{ brandId, brandName, logoUrl }] */
export const getFeaturedBrands = () => dataOf(http.get(`${BASE}/featured`))
export const getTopBrands = (top) => dataOf(http.get(`${BASE}/top-sales`, { params: { top } }))

/** A 到 Z 之後是 0-9：[{ letter, brands: [{ brandId, brandName, discountRate }] }] */
export const getBrandGroups = () => dataOf(http.get(`${BASE}/grouped`))

/** 品牌頁，內容見後端 BrandPageDto */
export const getBrandPage = (brandId) => dataOf(http.get(`${BASE}/${brandId}`))

/** 自己收藏的品牌編號 */
export const getFavoriteBrandIds = () => dataOf(http.get(`${BASE}/favorites`))
export const setBrandFavorite = (brandId, on) => http.put(`${BASE}/${brandId}/favorite`, { on })
