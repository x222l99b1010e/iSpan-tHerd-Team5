/** 會員與購物車的頁面對搜尋的人沒有用，請搜尋引擎不要收錄 */
export function setNoindex(on) {
  const current = document.querySelector('meta[name="robots"]')
  if (!on) return current?.remove()
  if (current) return
  const meta = document.createElement('meta')
  meta.name = 'robots'
  meta.content = 'noindex'
  document.head.append(meta)
}
