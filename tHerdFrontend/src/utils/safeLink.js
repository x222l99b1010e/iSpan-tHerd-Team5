// 後端給的連結（廣告、輪播、品牌橫幅）在跳轉前先檢查：
// 只放行站內路徑、# 與 http(s) 網址，避免 javascript:、data: 這類連結被執行。
export function isSafeLink(link) {
  if (typeof link !== 'string') return false
  const l = link.trim()
  if (l === '#') return true
  if (l.startsWith('/')) return !l.startsWith('//') && !l.startsWith('/\\')
  return /^https?:\/\//i.test(l)
}
