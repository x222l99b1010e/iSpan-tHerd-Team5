import { http, UPLOAD_TIMEOUT } from '@/api/http'

export const getTicketCategories = async () => (await http.get('/cs/tickets/categories')).data.data

/** 送出客服表單，回傳 { ticketId, attachmentFailed } */
export const createTicket = async ({ image, ...fields }) => {
  const form = new FormData()
  for (const [name, value] of Object.entries(fields)) form.append(name, value)
  if (image) form.append('image', image)
  return (await http.post('/cs/tickets', form, { timeout: UPLOAD_TIMEOUT })).data.data
}

export const getTicket = async (id) => (await http.get(`/cs/tickets/${id}`)).data.data

export const addTicketMessage = (id, message) => http.post(`/cs/tickets/${id}/messages`, { message })
