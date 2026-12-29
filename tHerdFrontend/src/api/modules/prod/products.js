import { http } from '@/api/http'

const BASE = '/prod/products'
const dataOf = async (request) => (await request).data.data

/** 條件見後端 ProductSearchDto；回傳 { items, total, page, pageSize } */
export const searchProducts = (query) => dataOf(http.post(`${BASE}/search`, query, { isQuery: true }))
export const getProduct = (id) => dataOf(http.get(`${BASE}/${id}`))
export const getBrands = () => dataOf(http.get(`${BASE}/brands`))
export const getAttributes = () => dataOf(http.get(`${BASE}/attributes`))

/** 分類與它的上一層、下一層：{ id, name, slug, parent, children } */
export const getCategory = (productTypeId) => dataOf(http.get(`${BASE}/categories/${productTypeId}`))

/** 收藏數、按讚數與自己有沒有收藏、按讚：{ favoriteCount, likeCount, isFavorited, isLiked } */
export const getReactions = (id) => dataOf(http.get(`${BASE}/${id}/reactions`))
export const setFavorite = (id, on) => dataOf(http.put(`${BASE}/${id}/favorite`, { on }))
export const setLike = (id, on) => dataOf(http.put(`${BASE}/${id}/like`, { on }))

/** 不能寫評價的原因；可以寫時是 null */
export const whyCannotReview = (id) => dataOf(http.get(`${BASE}/${id}/review-check`))
export const submitReview = (id, form) => http.post(`${BASE}/${id}/reviews`, form)

/** 登入時加到會員的購物車，沒登入時加到 sessionId 這位訪客的 */
export const addToCart = (form) => http.post(`${BASE}/add-to-cart`, form)
export const getCartCount = (sessionId) => dataOf(http.get(`${BASE}/cart-count`, { params: { sessionId } }))
