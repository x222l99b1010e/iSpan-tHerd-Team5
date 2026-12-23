<!-- 比較結果：同一種單位的營養素畫成一張圖，可以換圖表、匯出圖片與數據 -->
<template>
  <section class="p-4 rounded-3 bg-white panel">
    <div class="d-flex flex-wrap align-items-center gap-2 mb-2">
      <h2 class="h4 main-color-green-text mb-0 me-auto">比較結果（每 100 公克）</h2>
      <select v-model="type" class="form-select form-select-sm w-auto" aria-label="圖表類型">
        <option v-for="(chart, key) in COMPARISON_CHARTS" :key="key" :value="key">{{ chart.text }}</option>
      </select>
      <button type="button" class="btn btn-sm btn-outline-primary" :disabled="exporting || !charts.some((chart) => chart.option)" @click="exportPng"><i class="bi bi-download"></i> 匯出圖片</button>
      <button type="button" class="btn btn-sm btn-outline-primary" @click="exportCsv"><i class="bi bi-filetype-csv"></i> 匯出數據（CSV）</button>
    </div>
    <p class="small text-muted">「無資料」代表沒有這項檢驗數據，和 0 不同，圖上不畫，也不列入平均。{{ COMPARISON_CHARTS[type].note }}</p>

    <div v-for="chart in charts" :key="chart.unit" class="mb-4">
      <h3 class="h6 main-color-green-text">單位：{{ chart.unit }}</h3>
      <div v-if="chart.option" class="border rounded-3 bg-light p-2 overflow-auto">
        <EChart :option="chart.option" :label="`${foodNames.join('、')}的比較，單位 ${chart.unit}`" height="460px" :style="{ minWidth: `${chart.minWidth}px` }" />
      </div>
      <p v-else class="text-muted border rounded-3 bg-light p-3 mb-0">
        {{ COMPARISON_CHARTS[type].text }}至少要有 {{ COMPARISON_CHARTS[type].minAnalytes }} 種相同單位的營養素，這個單位只有 {{ chart.analytes.length }} 種，請換別的圖表。
      </p>
    </div>

    <details>
      <summary class="main-color-green-text fw-semibold">用表格看數據</summary>
      <div class="table-responsive mt-2">
        <table class="table table-sm table-striped mb-0">
          <thead>
            <tr>
              <th scope="col">營養素</th>
              <th v-for="food in comparison.foods" :key="food.sampleId" scope="col" class="text-end">{{ food.name }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="analyte in comparison.analytes" :key="analyte.analyteId">
              <th scope="row" class="fw-normal">{{ analyte.name }}</th>
              <td v-for="(value, index) in analyte.values" :key="index" class="text-end text-nowrap">{{ formatAmount(value, analyte.unit) }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </details>
  </section>
</template>

<script setup>
import { computed, ref } from 'vue'
import EChart from '@/components/ui/EChart.vue'
import { CHART_WIDTH, chartsToPng } from '@/utils/chartImage'
import { downloadBlob, downloadCsv } from '@/utils/download'
import { formatAmount, groupBy } from '@/utils/nutrition'
import { COMPARISON_CHARTS, comparisonLegend, comparisonOption, splitForExport } from '@/utils/nutritionCharts'
import { error as showError } from '@/utils/sweetalert'

const RATIO = '比值'
/** 每根長條與每種營養素之間至少留多寬，螢幕太窄時左右捲動 */
const BAR_WIDTH = 18
const ANALYTE_GAP = 40

const props = defineProps({
  /** 後端回傳的 { foods: [{ sampleId, name }], analytes: [{ name, unit, values }] } */
  comparison: { type: Object, required: true },
})

const type = ref('bar')
const foodNames = computed(() => props.comparison.foods.map((food) => food.name))
const charts = computed(() =>
  Array.from(groupBy(props.comparison.analytes, (analyte) => analyte.unit ?? RATIO), ([unit, analytes]) => ({
    unit,
    analytes,
    minWidth: analytes.length * (foodNames.value.length * BAR_WIDTH + ANALYTE_GAP),
    option: analytes.length < (COMPARISON_CHARTS[type.value].minAnalytes ?? 1) ? null : comparisonOption(type.value, foodNames.value, analytes, unit === RATIO ? null : unit),
  })),
)

const exporting = ref(false)
/** 所有單位排在同一張圖上 */
async function exportPng() {
  const { text, note, byFood, exportHeight } = COMPARISON_CHARTS[type.value]
  exporting.value = true
  try {
    const image = await chartsToPng({
      title: `食材營養比較：${text}`,
      notes: ['每 100 公克的含量，資料來源：tHerd 營養資料庫', note, byFood ? '' : `食材：${foodNames.value.join('、')}`].filter(Boolean),
      legend: comparisonLegend(type.value, foodNames.value),
      panels: charts.value
        .filter((chart) => chart.option)
        .flatMap(({ unit, analytes }) =>
          splitForExport(type.value, foodNames.value.length, analytes, CHART_WIDTH).map((part, index) => ({
            heading: index ? '' : `單位：${unit}`,
            option: comparisonOption(type.value, foodNames.value, part, unit === RATIO ? null : unit),
            height: exportHeight(part.length),
          })),
        ),
    })
    downloadBlob(image, `營養比較_${text}.png`)
  } catch {
    showError('圖片匯出失敗，請再試一次')
  } finally {
    exporting.value = false
  }
}

function exportCsv() {
  const rows = props.comparison.analytes.map((analyte) => [analyte.name, analyte.unit ?? RATIO, ...analyte.values.map((value) => value ?? '無資料')])
  downloadCsv([['營養素（每 100 公克）', '單位', ...foodNames.value], ...rows], '營養比較.csv')
}
</script>

<style scoped>
.panel {
  border: 1px solid #b0d5d5;
}
</style>
