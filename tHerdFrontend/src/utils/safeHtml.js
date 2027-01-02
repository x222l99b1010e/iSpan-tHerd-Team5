// 顯示後端 HTML（v-html）之前的白名單過濾。
// 第一層是後端存檔與輸出時的 HtmlWhitelist.cs；這裡是第二層，舊資料或繞過後端寫進資料庫的內容也擋得到。
// 兩邊的清單要一致，後台預覽看得到的前台才看得到，改一邊時另一邊也要改。
// 用 DOMParser 解析（解析出來的文件不會執行 script、不會載入圖片），只留下白名單的標籤與屬性。

const TEXT_TAGS = new Set([
  'a', 'abbr', 'b', 'blockquote', 'br', 'caption', 'code', 'col', 'colgroup', 'dd', 'del', 'div', 'dl', 'dt',
  'em', 'figcaption', 'figure', 'h1', 'h2', 'h3', 'h4', 'h5', 'h6', 'hr', 'i', 'img', 'ins', 'li', 'mark',
  'ol', 'p', 'pre', 's', 'small', 'span', 'strong', 'sub', 'sup', 'table', 'tbody', 'td', 'tfoot', 'th',
  'thead', 'tr', 'u', 'ul',
])
// 文章內容另外放行的媒體標籤
const MEDIA_TAGS = new Set(['picture', 'source', 'video', 'audio', 'iframe', 'time', 'aside'])
// 整個連同內容一起丟掉（不是只拿掉標籤）
const DROP_TAGS = new Set([
  'script', 'style', 'iframe', 'object', 'embed', 'form', 'input', 'button', 'textarea', 'select', 'option',
  'link', 'meta', 'base', 'svg', 'math', 'template', 'noscript', 'frame', 'frameset', 'applet', 'title', 'head',
])

const GLOBAL_ATTRS = new Set(['class', 'title', 'lang', 'dir'])
const TAG_ATTRS = {
  a: new Set(['href', 'target', 'rel']),
  img: new Set(['src', 'srcset', 'sizes', 'alt', 'width', 'height', 'loading']),
  source: new Set(['src', 'srcset', 'sizes', 'type', 'media']),
  video: new Set(['src', 'poster', 'controls', 'width', 'height', 'preload', 'loop', 'muted', 'playsinline']),
  audio: new Set(['src', 'controls', 'preload', 'loop']),
  iframe: new Set(['src', 'width', 'height', 'allowfullscreen', 'loading', 'frameborder']),
  table: new Set(['border', 'width']),
  time: new Set(['datetime']),
  td: new Set(['colspan', 'rowspan', 'align', 'width', 'height']),
  th: new Set(['colspan', 'rowspan', 'align', 'scope', 'width', 'height']),
  col: new Set(['span', 'width']),
  colgroup: new Set(['span']),
  ol: new Set(['start', 'type']),
}
const URL_ATTRS = new Set(['href', 'src', 'poster'])
// 文章裡「跳到某一段」用的 id，格式和後端相同
const ID_PATTERN = /^[A-Za-z][A-Za-z0-9_\-:.]{0,99}$/
const EMBED_HOSTS = new Set(['www.youtube.com', 'youtube.com', 'www.youtube-nocookie.com', 'player.vimeo.com'])
const STYLE_PROPS = new Set([
  'color', 'background-color', 'font-size', 'font-weight', 'font-style', 'font-family', 'text-align',
  'text-decoration', 'line-height', 'letter-spacing', 'width', 'max-width', 'height', 'margin', 'margin-top',
  'margin-right', 'margin-bottom', 'margin-left', 'min-width', 'max-height', 'min-height', 'padding', 'padding-top', 'padding-right', 'padding-bottom',
  'padding-left', 'border', 'border-top', 'border-right', 'border-bottom', 'border-left', 'border-radius',
  'border-color', 'border-style', 'border-width', 'border-collapse', 'border-spacing', 'vertical-align', 'display', 'float', 'list-style-type',
])

function isSafeUrl(value, attr, tag) {
  // 去掉空白與控制字元，瀏覽器會忽略網址裡的這些字元
  const v = String(value).trim().replace(/[^!-\uffff]/g, '')
  if (!v) return false
  if (v.startsWith('//')) return true // 和這個網站用同一種通訊協定
  if (/^(\/|\.\/|\.\.\/|#|\?)/.test(v)) return true
  const m = /^([a-z][a-z0-9+.-]*):/i.exec(v)
  if (!m) return true // 沒有通訊協定的相對路徑
  const scheme = m[1].toLowerCase()
  if (scheme === 'http' || scheme === 'https') return true
  if (attr === 'href' && (scheme === 'mailto' || scheme === 'tel')) return true
  if (tag === 'img' && attr === 'src') return /^data:image\/(png|jpe?g|gif|webp);base64,/i.test(v)
  return false
}

function cleanStyle(value) {
  const kept = []
  for (const part of String(value).split(';')) {
    const i = part.indexOf(':')
    if (i < 0) continue
    const prop = part.slice(0, i).trim().toLowerCase()
    const val = part.slice(i + 1).trim()
    if (!STYLE_PROPS.has(prop)) continue
    if (/url\s*\(|expression|javascript|@import|[<>\\]/i.test(val)) continue
    kept.push(`${prop}: ${val}`)
  }
  return kept.join('; ')
}

function cleanNode(node, rich) {
  for (const child of Array.from(node.childNodes)) {
    if (child.nodeType === 3) continue // 文字
    if (child.nodeType !== 1) { // 註解、處理指令等
      child.remove()
      continue
    }

    const tag = child.tagName.toLowerCase()
    const isMedia = rich && MEDIA_TAGS.has(tag)
    if (DROP_TAGS.has(tag) && !(tag === 'iframe' && isMedia)) {
      child.remove()
      continue
    }
    if (!TEXT_TAGS.has(tag) && !isMedia) {
      // 不認得的標籤：拿掉標籤，內容留下來繼續檢查
      cleanNode(child, rich)
      child.replaceWith(...Array.from(child.childNodes))
      continue
    }

    const allowed = TAG_ATTRS[tag]
    for (const attr of Array.from(child.attributes)) {
      const name = attr.name.toLowerCase()
      let keep = GLOBAL_ATTRS.has(name) || (allowed && allowed.has(name)) || (rich && name === 'id' && ID_PATTERN.test(attr.value))
      if (name === 'style') {
        const style = cleanStyle(attr.value)
        if (style) child.setAttribute('style', style)
        else child.removeAttribute('style')
        continue
      }
      if (keep && URL_ATTRS.has(name) && !isSafeUrl(attr.value, name, tag)) keep = false
      if (keep && name === 'target' && attr.value !== '_blank') keep = false
      if (!keep) child.removeAttribute(attr.name)
    }

    if (tag === 'iframe') {
      let ok = false
      try {
        const u = new URL(child.getAttribute('src') || '', 'https://invalid.local')
        ok = u.protocol === 'https:' && EMBED_HOSTS.has(u.hostname)
      } catch { /* 網址無法解析就不放行 */ }
      if (!ok) {
        child.remove()
        continue
      }
      child.setAttribute('referrerpolicy', 'strict-origin-when-cross-origin')
    }
    if (tag === 'a' && child.getAttribute('target') === '_blank') child.setAttribute('rel', 'noopener noreferrer')

    cleanNode(child, rich)
  }
}

/**
 * @param {string} html 後端回傳的 HTML
 * @param {{ rich?: boolean }} [opts] rich = true 時另外放行 picture、video、audio 與 YouTube／Vimeo 內嵌（文章內容用）
 * @returns {string} 過濾後的 HTML
 */
export function safeHtml(html, opts = {}) {
  if (html === null || html === undefined || html === '') return ''
  const doc = new DOMParser().parseFromString(`<body>${String(html)}</body>`, 'text/html')
  cleanNode(doc.body, opts.rich === true)
  return doc.body.innerHTML
}
