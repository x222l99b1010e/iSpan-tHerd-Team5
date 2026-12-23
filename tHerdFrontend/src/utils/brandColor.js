const DEFAULT = [0, 112, 131]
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
  if (!imageUrl) return DEFAULT
  try {
    const image = await loadImage(imageUrl)
    const canvas = document.createElement('canvas')
    canvas.width = canvas.height = SAMPLE_SIZE
    const context = canvas.getContext('2d')
    context.drawImage(image, 0, 0, SAMPLE_SIZE, SAMPLE_SIZE)
    return mostCommonColor(context.getImageData(0, 0, SAMPLE_SIZE, SAMPLE_SIZE).data) ?? DEFAULT
  } catch {
    return DEFAULT
  }
}

/** 給 style 用的變數：主色、淡底色、放在主色上的文字，以及放在白底上的文字 */
export function colorVars(color) {
  const rgb = color.join(', ')
  return {
    '--brand': `rgb(${rgb})`,
    '--brand-soft': `rgba(${rgb}, 0.1)`,
    '--on-brand': luma(color) > 130 ? '#1f2937' : '#fff',
    '--brand-text': luma(color) > 110 ? '#1f2937' : `rgb(${rgb})`,
  }
}
