import { safeHtml } from '@/utils/safeHtml'

/**
 * 把後端給的內容區塊整理成畫面要用的樣子，並列出標題當目錄
 * @param {{ type: string, content: string, alt: string }[]} blocks
 * @returns {{ blocks: object[], headings: { id: string, text: string, level: number }[] }}
 */
export function parseArticle(blocks) {
  const headings = []
  const parsed = blocks.map(({ type, content, alt }) => {
    if (type === 'richtext') return { type, html: addHeadingIds(content, headings) }
    if (type === 'cta') return { type, link: parseCta(content) }
    return { type, url: content, alt }
  })
  return { blocks: parsed, headings }
}

function addHeadingIds(html, headings) {
  const { body } = new DOMParser().parseFromString(safeHtml(html, { rich: true }), 'text/html')
  for (const element of body.querySelectorAll('h2, h3')) {
    const text = element.textContent.trim()
    if (!text) continue
    // 作者自己設的 id 留著，文章裡跳到這一段的連結才有作用
    if (!element.id || headings.some((heading) => heading.id === element.id)) element.id = `section-${headings.length + 1}`
    headings.push({ id: element.id, text, level: Number(element.tagName[1]) })
  }
  return body.innerHTML
}

function parseCta(content) {
  try {
    return JSON.parse(content) ?? {}
  } catch {
    return {}
  }
}
