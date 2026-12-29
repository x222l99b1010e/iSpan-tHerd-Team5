/** 網站的主色 */
export const DEFAULT_COLOR = [0, 112, 131]
/** 圖片先縮小再數顏色，夠看出主色又不會慢 */
const SAMPLE_SIZE = 64
const luma = ([r, g, b]) => 0.2126 * r + 0.7152 * g + 0.0722 * b

function loadImage(url) {
  return new Promise((resolve, reject) => {
    const image = new Image()
    image.crossOrigin = 'anonymous'
    image.onload = () => resolve(image)
    image.onerror = reject
    image.src = url
  })
}

/** 相近的顏色算同一組，回傳點數最多那一組的平均值；太暗或太亮的不算 */
function mostCommonColor(pixels) {
  const groups = new Map()
  for (let i = 0; i < pixels.length; i += 4) {
    const color = [pixels[i], pixels[i + 1], pixels[i + 2]]
    if (pixels[i + 3] < 128 || luma(color) < 40 || luma(color) > 235) continue
    const key = color.map((value) => value >> 5).join()
    const group = groups.get(key) ?? { count: 0, sum: [0, 0, 0] }
    group.count++
    color.forEach((value, channel) => (group.sum[channel] += value))
    groups.set(key, group)
  }
  const top = [...groups.values()].sort((a, b) => b.count - a.count)[0]
  return top?.sum.map((value) => Math.round(value / top.count))
}

/** 從橫幅圖片取出現最多的顏色當主色；沒有圖片或讀不到時用網站的主色 */
export async function brandColor(imageUrl) {
  if (!imageUrl) return DEFAULT_COLOR
  try {
    const image = await loadImage(imageUrl)
    const canvas = document.createElement('canvas')
    canvas.width = canvas.height = SAMPLE_SIZE
    const context = canvas.getContext('2d')
    context.drawImage(image, 0, 0, SAMPLE_SIZE, SAMPLE_SIZE)
    return mostCommonColor(context.getImageData(0, 0, SAMPLE_SIZE, SAMPLE_SIZE).data) ?? DEFAULT_COLOR
  } catch {
    return DEFAULT_COLOR
  }
}

/** WCAG 的對比，一般大小的文字要 4.5 以上 */
function contrast(a, b) {
  const [light, dark] = [a, b]
    .map((color) => luma(color.map((value) => value / 255).map((value) => (value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4))))
    .sort((x, y) => y - x)
  return (light + 0.05) / (dark + 0.05)
}

const WHITE = [255, 255, 255]
const BLACK = [0, 0, 0]
/** 淡底色比白底暗一點，所以比 4.5 多留一些 */
const READABLE = 5.2

/** 太淺的主色加深到在白底上看得清楚 */
function darken(color) {
  let text = color
  while (contrast(text, WHITE) < READABLE) text = text.map((value) => value * 0.92)
  return text.map(Math.round)
}

/** 給 style 用的變數：主色、淡底色、放在主色上的文字，以及放在白底上的文字 */
export function colorVars(color) {
  const rgb = color.join(', ')
  return {
    '--brand': `rgb(${rgb})`,
    '--brand-soft': `rgba(${rgb}, 0.1)`,
    '--on-brand': contrast(color, WHITE) >= contrast(color, BLACK) ? '#fff' : '#000',
    '--brand-text': `rgb(${darken(color).join(', ')})`,
  }
}
