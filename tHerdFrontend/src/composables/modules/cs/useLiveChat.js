import { onBeforeUnmount, onMounted, ref } from 'vue'
import { HubConnectionBuilder } from '@microsoft/signalr'
import { useAuthStore } from '@/stores/auth'
import { API_ORIGIN } from '@/utils/apiOrigin'

// 訪客回到同一段對話用的憑證，只留在這個分頁
const TICKET_KEY = 'tHerd.chat'
const RETRY_MS = 10_000

/** 和客服人員的即時對話。會員的對話跟著帳號，訪客的對話跟著這個分頁 */
export function useLiveChat() {
  const auth = useAuthStore()
  const messages = ref([])
  /** connecting、connected、failed */
  const state = ref('connecting')
  const isStaffOnline = ref(false)
  let connection = null
  let retryTimer = 0
  let closed = false

  async function call(method, ...args) {
    const result = await connection.invoke(method, ...args)
    if (result.success) return result.data
    throw Object.assign(new Error(result.message), { isExpected: true })
  }

  function add(message) {
    if (!messages.value.some((m) => m.messageId === message.messageId)) messages.value.push(message)
  }

  async function enter() {
    const opened = await call('Open', auth.isAuthenticated ? null : sessionStorage.getItem(TICKET_KEY))
    messages.value = opened.messages
    isStaffOnline.value = opened.isStaffOnline
    state.value = 'connected'
  }

  async function connect() {
    clearTimeout(retryTimer)
    state.value = 'connecting'
    try {
      await connection.start()
      if (closed) return connection.stop()
      await enter()
    } catch (err) {
      console.error('即時客服連線失敗', err)
      await connection.stop()
      // 憑證失效時聊天室不讓連線。這支會跟著續期，換到新的憑證就馬上重連
      const token = auth.accessToken
      if (token) await auth.reloadUser().catch(() => {})
      retryLater(auth.accessToken === token ? RETRY_MS : 0)
    }
  }

  function retryLater(delay = RETRY_MS) {
    if (closed) return
    clearTimeout(retryTimer)
    state.value = 'failed'
    retryTimer = setTimeout(connect, delay)
  }

  onMounted(() => {
    connection = new HubConnectionBuilder()
      .withUrl(`${API_ORIGIN}/chatHub`, { accessTokenFactory: () => auth.getFreshToken() })
      .withAutomaticReconnect()
      .build()
    connection.on('ReceiveMessage', add)
    connection.on('StaffOnlineChanged', (isOnline) => (isStaffOnline.value = isOnline))
    connection.onreconnecting(() => (state.value = 'connecting'))
    connection.onreconnected(() => enter().catch(() => connection.stop()))
    // 自動重連也放棄了；一開始就連不上的由 connect 處理
    connection.onclose(() => state.value !== 'failed' && retryLater())
    connect()
  })
  onBeforeUnmount(() => {
    closed = true
    clearTimeout(retryTimer)
    connection.stop()
  })

  async function send(text) {
    const { message, ticket } = await call('Send', text)
    if (ticket) sessionStorage.setItem(TICKET_KEY, ticket)
    add(message)
  }

  return { messages, state, isStaffOnline, connect, send }
}
