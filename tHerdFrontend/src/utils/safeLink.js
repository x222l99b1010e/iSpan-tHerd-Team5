// 站內路徑：「/」開頭，但不能是會跳到別的網站的「//」「/\」
function isSitePath(path) {
  return path.startsWith('/') && !path.startsWith('//') && !path.startsWith('/\\')
}

// 後端給的連結（廣告、輪播、品牌橫幅）在跳轉前先檢查：
// 只放行站內路徑、# 與 http(s) 網址，避免 javascript:、data: 這類連結被執行。
export function isSafeLink(link) {
  if (typeof link !== 'string') return false
  const l = link.trim()
  return l === '#' || isSitePath(l) || /^https?:\/\//i.test(l)
}

/** 登入後要回到的頁面（網址上的 redirect）；不是站內路徑就用 fallback */
export function safePath(path, fallback = '/') {
  return typeof path === 'string' && isSitePath(path) ? path : fallback
}
