/**
 * 送出後端產生的綠界付款表單，瀏覽器會離開本站
 * @param {string} html - 後端回傳的表單
 */
export function submitEcpayForm(html) {
  const form = new DOMParser().parseFromString(html ?? '', 'text/html').querySelector('form')
  if (!form) throw new Error('付款表單的內容不正確')
  document.body.appendChild(form)
  form.submit()
}
