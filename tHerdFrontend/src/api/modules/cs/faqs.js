import { http } from '@/api/http'
import { useAuthStore } from '@/stores/auth'

/** 各分類與分類裡的常見問題 */
export const getFaqGroups = async () => (await http.get('/cs/faqs')).data.data

export const searchFaqs = async (keyword, limit, signal) => (await http.get('/cs/faqs/search', { params: { q: keyword, limit }, signal })).data.data

/** 智能客服：回傳 { text, faqs, showContact } */
export const askFaq = async (message) => (await http.post('/cs/faqs/ask', { message }, { isQuery: true })).data.data

/** 同一個人對同一則只算一次；沒有登入時用訪客編號分辨 */
export async function sendFaqFeedback(faqId, isHelpful) {
  const auth = useAuthStore()
  const guestId = auth.isAuthenticated ? undefined : await auth.ensureGuest()
  await http.post(`/cs/faqs/${faqId}/feedback`, { isHelpful, guestId })
}
