import { BarChart, BoxplotChart, HeatmapChart, LineChart, RadarChart } from 'echarts/charts'
import { GridComponent, LegendComponent, RadarComponent, TitleComponent, TooltipComponent, VisualMapComponent } from 'echarts/components'
import { format, init, use } from 'echarts/core'
import { LabelLayout } from 'echarts/features'
import { CanvasRenderer } from 'echarts/renderers'

use([
  BarChart, BoxplotChart, HeatmapChart, LineChart, RadarChart,
  GridComponent, LegendComponent, RadarComponent, TitleComponent, TooltipComponent, VisualMapComponent,
  LabelLayout, CanvasRenderer,
])

export const createChart = (element) => init(element)

/** 提示框的內容是 HTML，資料裡的文字放進去之前要先編碼 */
export const escapeHtml = (text) => format.encodeHTML(String(text ?? ''))

const EXPORT_SIZE = { width: 1200, height: 750 }
const TITLE_HEIGHT = 80

/** 另外畫一張固定大小、有標題的圖，回傳 PNG 的 data URL；畫面上的圖不受影響 */
export function chartToPng(option, title, subtitle) {
  const element = document.createElement('div')
  const chart = init(element, null, EXPORT_SIZE)
  try {
    chart.setOption({
      ...option,
      animation: false,
      title: { text: title, subtext: subtitle, left: 'center', top: 12 },
      ...(option.grid && { grid: { ...option.grid, top: (option.grid.top ?? 0) + TITLE_HEIGHT } }),
    })
    return chart.getDataURL({ type: 'png', pixelRatio: 2, backgroundColor: '#fff' })
  } finally {
    chart.dispose()
  }
}
