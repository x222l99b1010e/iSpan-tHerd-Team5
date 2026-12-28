// 正在付款的訂單編號，回來之後才知道要等哪一張的結果。只留在這個分頁
const PAYING_KEY = 'tHerd.paying'

/** 從綠界回來時讀出剛才付款的訂單編號，讀過就清掉 */
export function takePayingOrderNo() {
  const orderNo = sessionStorage.getItem(PAYING_KEY)
  sessionStorage.removeItem(PAYING_KEY)
  return orderNo
}

/**
 * 送出後端產生的綠界付款表單，瀏覽器會離開本站
 * @param {string} html - 後端回傳的表單
 * @param {string} orderNo - 要付款的訂單編號
 */
export function submitEcpayForm(html, orderNo) {
  const form = new DOMParser().parseFromString(html ?? '', 'text/html').querySelector('form')
  if (!form) throw new Error('付款表單的內容不正確')
  sessionStorage.setItem(PAYING_KEY, orderNo)
  document.body.appendChild(form)
  form.submit()
}
