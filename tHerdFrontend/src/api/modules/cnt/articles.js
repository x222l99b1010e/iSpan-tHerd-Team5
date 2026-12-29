import { http } from '@/api/http'

/** 後端會先查上一次付款的結果再建立新的付款，比一般請求久 */
const PAYMENT_TIMEOUT = 90_000

export const getArticleCategories = async () => (await http.get('/cnt/articles/categories')).data.data

/** 最新的幾篇文章 */
export const getLatestArticles = async (count) => (await http.get('/cnt/articles', { params: { pageSize: count } })).data.data.items

export const getArticle = async (id) => (await http.get(`/cnt/articles/${id}`)).data.data

/** 文章標籤 { tagId, tagName } */
export const getTag = async (id) => (await http.get(`/cnt/tags/${id}`)).data.data

/** 開始購買文章，回傳 { isPaid, paymentUrl } */
export const startPurchase = async (id) => (await http.post(`/cnt/articles/${id}/purchase`, null, { timeout: PAYMENT_TIMEOUT })).data.data
