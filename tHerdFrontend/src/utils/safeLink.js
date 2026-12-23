// 站內路徑：「/」開頭，但不能是會跳到別的網站的「//」「/\」
function isSitePath(path) {
  return path.startsWith('/') && !path.startsWith('//') && !path.startsWith('/\\')
}

/**
 * 後台填的連結（廣告、輪播、品牌橫幅）。只放行站內路徑與 http(s) 網址，避免 javascript:、data: 這類連結被執行
 * @returns {{ href: string, path: string | null } | null} path 有值代表是站內的頁面；沒有連結或不能打開時是 null
 */
export function parseLink(link) {
  const text = String(link ?? '').trim()
  if (!isSitePath(text) && !/^https?:\/\//i.test(text)) return null
  if (!URL.canParse(text, window.location.origin)) return null
  const { href, origin, pathname, search, hash } = new URL(text, window.location.origin)
  return { href, path: origin === window.location.origin ? pathname + search + hash : null }
}

/** 登入後要回到的頁面（網址上的 redirect）；不是站內路徑就用 fallback */
export function safePath(path, fallback = '/') {
  return typeof path === 'string' && isSitePath(path) ? path : fallback
}
