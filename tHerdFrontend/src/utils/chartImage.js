import { MAIN_COLOR } from '@/constants/colors'
import { drawChart } from '@/utils/echarts'

const WIDTH = 1200
const PADDING = 40
const INNER = WIDTH - PADDING * 2
/** 圖表放大幾倍，圖上的字才不會比標題小太多 */
const SCALE = 1.25
/** 圖片太大時有些手機的瀏覽器畫不出來 */
const MAX_PIXELS = 16_000_000
const TEXT = '#212529'
const MUTED = '#5c636a'

/** 圖表自己的座標有多寬，用來算一排放得下幾項 */
export const CHART_WIDTH = INNER / SCALE

/** 圖例另外畫在標題下面，圖表裡的就不用了；色階拿掉能拖拉的把手，兩端改標數字 */
function forImage(option) {
  if (option.visualMap) {
    const { min, max, formatter } = option.visualMap
    return { ...option, visualMap: { ...option.visualMap, calculable: false, text: [formatter(max), formatter(min)] } }
  }
  if (!option.legend) return option
  return {
    ...option,
    legend: { show: false },
    ...(option.grid && { grid: { ...option.grid, bottom: 12 } }),
    ...(option.radar && { radar: { ...option.radar, center: ['50%', '52%'], radius: '72%' } }),
  }
}

/**
 * 把圖表排成一張 PNG：標題、說明、圖例，接著一區一區往下排
 * @param {object} image
 * @param {string} image.title
 * @param {string[]} image.notes 標題下面的說明，一項一段，太長會換行
 * @param {{ name: string, color: string }[]} [image.legend]
 * @param {{ heading?: string, option: object, height: number }[]} image.panels
 * @returns {Promise<Blob>}
 */
export function chartsToPng({ title, notes, legend = [], panels }) {
  const font = getComputedStyle(document.body).fontFamily
  const canvas = document.createElement('canvas')
  const context = canvas.getContext('2d')
  const steps = []
  let y = PADDING

  const setFont = (size, weight = 400) => (context.font = `${weight} ${size}px ${font}`)
  function addText(text, { size, weight, color, lineHeight }) {
    setFont(size, weight)
    for (const row of wrap(context, text)) {
      const top = y
      steps.push(() => {
        setFont(size, weight)
        context.fillStyle = color
        context.fillText(row, PADDING, top + lineHeight / 2)
      })
      y += lineHeight
    }
  }

  addText(title, { size: 30, weight: 700, color: MAIN_COLOR, lineHeight: 44 })
  for (const note of notes) addText(note, { size: 17, color: MUTED, lineHeight: 28 })
  if (legend.length) {
    y += 10
    addLegend()
  }
  for (const { heading, option, height } of panels) {
    if (heading) {
      y += 24
      addText(heading, { size: 20, weight: 700, color: TEXT, lineHeight: 32 })
    }
    y += 8
    const top = y
    steps.push((ratio) => context.drawImage(drawChart(forImage(option), CHART_WIDTH, height, SCALE * ratio, font), PADDING, top, INNER, height * SCALE))
    y += height * SCALE
  }

  function addLegend() {
    const ROW = 30
    setFont(17)
    let x = PADDING
    for (const { name, color } of legend) {
      const width = 24 + context.measureText(name).width
      if (x > PADDING && x + width > WIDTH - PADDING) {
        x = PADDING
        y += ROW
      }
      const [left, middle] = [x, y + ROW / 2]
      steps.push(() => {
        context.fillStyle = color
        context.beginPath()
        context.arc(left + 8, middle, 7, 0, Math.PI * 2)
        context.fill()
        setFont(17)
        context.fillStyle = TEXT
        context.fillText(name, left + 22, middle)
      })
      x += width + 22
    }
    y += ROW
  }

  const height = y + PADDING
  const ratio = Math.min(2, Math.sqrt(MAX_PIXELS / (WIDTH * height)))
  canvas.width = Math.round(WIDTH * ratio)
  canvas.height = Math.round(height * ratio)
  context.scale(ratio, ratio)
  context.fillStyle = '#fff'
  context.fillRect(0, 0, WIDTH, height)
  context.textBaseline = 'middle'
  for (const draw of steps) draw(ratio)
  return new Promise((resolve, reject) => canvas.toBlob((blob) => (blob ? resolve(blob) : reject(new Error('圖片產生失敗'))), 'image/png'))
}

function wrap(context, text) {
  const rows = []
  let row = ''
  for (const char of text) {
    if (row && context.measureText(row + char).width > INNER) {
      rows.push(row)
      row = ''
    }
    row += char
  }
  return [...rows, row]
}
