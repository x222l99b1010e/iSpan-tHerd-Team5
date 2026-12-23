import { API_ORIGIN } from '@/utils/apiOrigin'

const STATE_KEY = 'tHerd.google-state'

/**
 * 前往 Google 登入。帶一組亂數出去，回來時核對，確定是這個瀏覽器自己開始的登入，
 * 不是別人把他的登入連結傳過來
 */
export function startGoogleSignIn({ back, rememberMe }) {
  const state = crypto.randomUUID()
  sessionStorage.setItem(STATE_KEY, state)
  const query = new URLSearchParams({ state, rememberMe, redirect: back })
  window.location.assign(`${API_ORIGIN}/api/auth/ExternalLogin?${query}`)
}

/** 核對帶回來的亂數，每組只能用一次 */
export function isMyGoogleSignIn(state) {
  const expected = sessionStorage.getItem(STATE_KEY)
  sessionStorage.removeItem(STATE_KEY)
  return Boolean(expected) && expected === state
}
