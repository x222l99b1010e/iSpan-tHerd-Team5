import { escapeHtml } from '@/utils/echarts'
import { formatAmount, formatNumber } from '@/utils/nutrition'

const MAIN = 'rgb(0, 112, 131)'

/** 一種食材固定用一個顏色，最多比較六種 */
const FOOD_COLORS = ['#257de0', '#f47230', '#00b894', '#f2a600', '#ee7fac', '#008a17']

/** 上下左右留白，座標軸的文字不會超出圖外 */
const grid = (sizes) => ({ left: 12, right: 24, top: 24, bottom: 56, outerBoundsMode: 'same', outerBoundsContain: 'axisLabel', ...sizes })
const nameAxis = (names) => ({ type: 'category', data: names, axisLabel: { interval: 0, width: 84, overflow: 'break' } })
const legend = { bottom: 4, type: 'scroll', icon: 'circle' }
const line = (marker, name, text) => `<div>${marker}${escapeHtml(name)}：<b>${escapeHtml(text)}</b></div>`
const heading = (text) => `<strong>${escapeHtml(text)}</strong>`

/**
 * 一種食材含量最多的營養素
 * @param {'bar' | 'radar'} type
 * @param {{ name: string, value: number, unit: string, grams: number }[]} items
 */
export function topNutrientsOption(type, items) {
  const amount = (index) => formatAmount(items[index].value, items[index].unit)
  if (type === 'radar') {
    const max = Math.max(...items.map((item) => item.grams)) || 1
    return {
      color: [MAIN],
      tooltip: { confine: true, formatter: () => items.map((item, index) => line('', item.name, amount(index))).join('') },
      radar: { radius: '65%', indicator: items.map(({ name }) => ({ name, max })) },
      series: [{ type: 'radar', areaStyle: { opacity: 0.16 }, data: [{ value: items.map((item) => item.grams) }] }],
    }
  }
  return {
    color: [MAIN],
    grid: grid({ top: 8, right: 80, bottom: 36 }),
    tooltip: { trigger: 'axis', confine: true, formatter: ([{ dataIndex, marker, name }]) => line(marker, name, amount(dataIndex)) },
    xAxis: { type: 'value', name: '公克', nameLocation: 'middle', nameGap: 24, axisLabel: { formatter: formatNumber, hideOverlap: true } },
    yAxis: { type: 'category', inverse: true, data: items.map((item) => item.name), axisLabel: { width: 130, overflow: 'truncate' } },
    series: [
      {
        type: 'bar',
        barMaxWidth: 22,
        itemStyle: { borderRadius: [0, 4, 4, 0] },
        label: { show: true, position: 'right', formatter: ({ dataIndex }) => amount(dataIndex) },
        data: items.map((item) => item.grams),
      },
    ],
  }
}

export const COMPARISON_CHARTS = {
  bar: { text: '長條圖', build: barOption },
  radar: { text: '雷達圖', minAnalytes: 3, note: '雷達圖的每一軸以選到的食材裡最高的含量當作最外圈，沒有資料的會落在中心點。', build: radarOption },
  heatmap: { text: '熱圖', build: heatmapOption },
  stacked: { text: '百分比堆疊圖', note: '百分比堆疊圖是每種食材佔這項營養素合計的比例，不是含量。', build: stackedOption },
  boxplot: { text: '箱型圖', note: '箱型圖是選到的食材在這項營養素的分布：最小值、四分位數、中位數與最大值。', build: boxplotOption },
}

/**
 * 幾種食材的比較圖，analytes 要是同一個單位的
 * @param {keyof typeof COMPARISON_CHARTS} type
 * @param {string[]} foods 食材名稱
 * @param {{ name: string, values: (number | null)[] }[]} analytes values 和 foods 的順序相同
 */
export const comparisonOption = (type, foods, analytes, unit) => ({ color: FOOD_COLORS, ...COMPARISON_CHARTS[type].build(foods, analytes, unit) })

const valuesOf = (analyte) => analyte.values.filter((value) => value !== null)
const sum = (values) => values.reduce((total, value) => total + value, 0)

function barOption(foods, analytes, unit) {
  const averages = analytes.map(valuesOf).map((values) => (values.length ? sum(values) / values.length : null))
  return {
    grid: grid(),
    legend,
    tooltip: {
      trigger: 'axis',
      confine: true,
      axisPointer: { type: 'shadow' },
      formatter: (points) => heading(points[0].name) + points.map((point) => line(point.marker, point.seriesName, formatAmount(point.value ?? null, unit))).join(''),
    },
    xAxis: nameAxis(analytes.map((analyte) => analyte.name)),
    yAxis: { type: 'value', axisLabel: { formatter: formatNumber } },
    series: [
      ...foods.map((name, index) => ({
        name,
        type: 'bar',
        barMaxWidth: 26,
        itemStyle: { borderRadius: [4, 4, 0, 0] },
        label: { show: true, position: 'top', fontSize: 11, formatter: ({ value }) => formatNumber(value) },
        labelLayout: { hideOverlap: true },
        data: analytes.map((analyte) => analyte.values[index]),
      })),
      // 不同營養素之間沒有連續關係，只畫一小段橫線標出平均
      { name: '平均值', type: 'line', color: '#495057', symbol: 'rect', symbolSize: [36, 2], showAllSymbol: true, lineStyle: { width: 0 }, data: averages },
    ],
  }
}

function radarOption(foods, analytes, unit) {
  return {
    legend,
    tooltip: {
      confine: true,
      formatter: ({ dataIndex, marker, name }) => heading(name) + analytes.map((analyte) => line(marker, analyte.name, formatAmount(analyte.values[dataIndex], unit))).join(''),
    },
    radar: { radius: '62%', center: ['50%', '47%'], indicator: analytes.map((analyte) => ({ name: analyte.name, max: Math.max(...valuesOf(analyte), 0) || 1 })) },
    series: [
      {
        type: 'radar',
        areaStyle: { opacity: 0.08 },
        data: foods.map((name, index) => ({ name, value: analytes.map((analyte) => analyte.values[index] ?? 0) })),
      },
    ],
  }
}

function heatmapOption(foods, analytes, unit) {
  // 「-」是沒有值，那一格會留白
  const data = analytes.flatMap((analyte, row) => foods.map((_, column) => [column, row, analyte.values[column] ?? '-']))
  return {
    grid: grid({ bottom: 72 }),
    tooltip: { confine: true, formatter: ({ data: [column, row], marker }) => heading(analytes[row].name) + line(marker, foods[column], formatAmount(analytes[row].values[column], unit)) },
    xAxis: nameAxis(foods),
    yAxis: { type: 'category', inverse: true, data: analytes.map((analyte) => analyte.name) },
    visualMap: {
      min: 0,
      max: Math.max(...analytes.flatMap(valuesOf), 0) || 1,
      calculable: true,
      orient: 'horizontal',
      left: 'center',
      bottom: 0,
      formatter: formatNumber,
      inRange: { color: ['#e9f6f6', '#4fb0bc'] },
    },
    series: [{ type: 'heatmap', data, label: { show: true, color: '#212529', formatter: ({ data: [, , value] }) => formatNumber(value) }, itemStyle: { borderColor: '#fff', borderWidth: 2 } }],
  }
}

function stackedOption(foods, analytes) {
  const percents = analytes.map((analyte) => {
    const total = sum(valuesOf(analyte))
    return analyte.values.map((value) => (value === null || !total ? null : (value / total) * 100))
  })
  const percentText = (value) => (value == null ? '無資料' : `${value.toFixed(1)}%`)
  return {
    grid: grid(),
    legend,
    tooltip: {
      trigger: 'axis',
      confine: true,
      axisPointer: { type: 'shadow' },
      formatter: (points) => heading(points[0].name) + points.map((point) => line(point.marker, point.seriesName, percentText(point.value))).join(''),
    },
    xAxis: nameAxis(analytes.map((analyte) => analyte.name)),
    yAxis: { type: 'value', max: 100, axisLabel: { formatter: '{value}%' } },
    series: foods.map((name, index) => ({
      name,
      type: 'bar',
      stack: 'total',
      barMaxWidth: 48,
      itemStyle: { borderColor: '#fff', borderWidth: 1 },
      label: { show: true, color: '#212529', fontSize: 11, formatter: ({ value }) => percentText(value) },
      labelLayout: { hideOverlap: true },
      data: percents.map((values) => values[index]),
    })),
  }
}

function boxplotOption(_, analytes, unit) {
  const boxes = analytes.map((analyte) => {
    const values = valuesOf(analyte).sort((a, b) => a - b)
    return values.length ? [0, 0.25, 0.5, 0.75, 1].map((position) => quantile(values, position)) : []
  })
  const LABELS = ['最小值', '第一四分位數', '中位數', '第三四分位數', '最大值']
  return {
    color: [MAIN],
    grid: grid({ bottom: 16 }),
    tooltip: { confine: true, formatter: ({ dataIndex, name }) => heading(name) + LABELS.map((label, index) => line('', label, formatAmount(boxes[dataIndex][index] ?? null, unit))).join('') },
    xAxis: nameAxis(analytes.map((analyte) => analyte.name)),
    yAxis: { type: 'value', axisLabel: { formatter: formatNumber } },
    series: [{ type: 'boxplot', boxWidth: [14, 40], data: boxes }],
  }
}

function quantile(sorted, position) {
  const index = (sorted.length - 1) * position
  const low = Math.floor(index)
  return sorted[low] + (index - low) * ((sorted[low + 1] ?? sorted[low]) - sorted[low])
}
