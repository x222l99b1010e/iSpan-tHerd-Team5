import { BarChart, BoxplotChart, HeatmapChart, LineChart, RadarChart } from 'echarts/charts'
import { GridComponent, LegendComponent, RadarComponent, TooltipComponent, VisualMapComponent } from 'echarts/components'
import { format, init, use } from 'echarts/core'
import { LabelLayout } from 'echarts/features'
import { CanvasRenderer } from 'echarts/renderers'

use([
  BarChart, BoxplotChart, HeatmapChart, LineChart, RadarChart,
  GridComponent, LegendComponent, RadarComponent, TooltipComponent, VisualMapComponent,
  LabelLayout, CanvasRenderer,
])

export const createChart = (element) => init(element)

/** 提示框的內容是 HTML，資料裡的文字放進去之前要先編碼 */
export const escapeHtml = (text) => format.encodeHTML(String(text ?? ''))

/** 另外畫一張固定大小的圖，回傳 canvas；畫面上的圖不受影響 */
export function drawChart(option, width, height, pixelRatio, fontFamily) {
  const chart = init(document.createElement('div'), null, { width, height })
  try {
    chart.setOption({ ...option, animation: false, textStyle: { fontFamily } })
    return chart.renderToCanvas({ pixelRatio, backgroundColor: '#fff' })
  } finally {
    chart.dispose()
  }
}
