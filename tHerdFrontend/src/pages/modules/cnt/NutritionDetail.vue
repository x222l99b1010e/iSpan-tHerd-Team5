<!-- 一種食材的營養成分 -->
<template>
  <div>
    <button type="button" class="btn btn-sm btn-outline-primary mb-3" @click="backToList"><i class="bi bi-arrow-left"></i> 查詢其他食材</button>

    <div v-if="errorMessage" class="text-center py-5">
      <p class="fs-5">{{ errorMessage }}</p>
      <button v-if="canRetry" type="button" class="btn btn-primary" @click="load">重新載入</button>
    </div>
    <p v-else-if="!food" class="text-center text-muted py-5">載入中…</p>

    <template v-else>
      <section class="panel p-4 mb-4">
        <h1 class="h2 page-title mb-1">{{ food.name }}</h1>
        <p v-if="food.nameEn" class="text-muted mb-2">{{ food.nameEn }}</p>
        <p class="mb-2">
          <span class="badge rounded-pill main-color-green me-2">{{ food.categoryName }}</span>
          <span v-if="energy" class="badge rounded-pill bg-warning text-dark">熱量 {{ formatAmount(energy.value, energy.unit) }}</span>
        </p>
        <p v-if="food.aliasName" class="mb-1">別名：{{ food.aliasName }}</p>
        <p v-if="food.description" class="mb-0">{{ food.description }}</p>
        <p class="small text-muted mt-3 mb-0">數值以每 100 公克計算。「無資料」代表沒有這項檢驗數據，和 0 不同；含量是 0 的營養素平常不列出，搜尋時會列出。</p>
      </section>

      <section class="panel p-4 mb-4">
        <div class="d-flex flex-wrap align-items-center gap-3 mb-3">
          <h2 class="h4 main-color-green-text mb-0">含量最多的營養素</h2>
          <div class="d-flex flex-wrap gap-2 ms-md-auto">
            <select v-if="canShowRadar" v-model="chartType" class="form-select form-select-sm w-auto" aria-label="圖表類型">
              <option value="bar">長條圖</option>
              <option value="radar">雷達圖</option>
            </select>
            <select v-model.number="topCount" class="form-select form-select-sm w-auto" aria-label="顯示幾項">
              <option :value="5">前 5 項</option>
              <option :value="10">前 10 項</option>
            </select>
            <button type="button" class="btn btn-sm btn-outline-primary" :disabled="exporting || !chartOption" @click="exportPng"><i class="bi bi-download"></i> 匯出圖片</button>
          </div>
        </div>
        <EChart v-if="chartOption" :option="chartOption" :label="chartTitle" />
        <p v-else class="text-center text-muted py-5">這種食材沒有可以比較的重量數據</p>
        <p class="small text-muted mb-0">不同單位先換算成公克再比較；水分、灰分，以及不是重量的熱量與國際單位（IU）不列入。</p>
      </section>

      <section class="panel p-4">
        <div class="d-flex flex-wrap align-items-center gap-2 mb-3">
          <h2 class="h4 main-color-green-text mb-0 me-auto">營養成分</h2>
          <input v-model.trim="keyword" type="search" class="form-control form-control-sm search" placeholder="搜尋營養素，例如：鈣" aria-label="搜尋營養素" />
          <select v-model="sort" class="form-select form-select-sm w-auto" aria-label="排序">
            <option v-for="(text, value) in SORTS" :key="value" :value="value">{{ text }}</option>
          </select>
          <button type="button" class="btn btn-sm btn-outline-primary" :disabled="keyword !== ''" @click="toggleAll">
            <i class="bi" :class="allOpen ? 'bi-arrows-collapse' : 'bi-arrows-expand'"></i> {{ allOpen ? '全部收合' : '全部展開' }}
          </button>
        </div>
        <p v-if="!groups.length" class="text-center text-muted py-4 mb-0">找不到符合的營養素</p>
        <NutrientGroup v-for="group in groups" :key="group.name" :name="group.name" :note="`${group.items.length} 項`" :index="categories.indexOf(group.name)" :open="isOpen(group.name)" @toggle="toggle(group.name)">
          <div v-for="nutrient in group.items" :key="nutrient.analyteId" class="item">
            <span>{{ nutrient.name }}</span>
            <strong class="ms-auto text-nowrap" :class="{ 'fw-normal text-muted': nutrient.value === null }">{{ formatAmount(nutrient.value, nutrient.unit) }}</strong>
          </div>
        </NutrientGroup>
      </section>
    </template>
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { errorText } from '@/api/http'
import { getFood } from '@/api/modules/cnt/nutrition'
import NutrientGroup from '@/components/modules/cnt/nutrition/NutrientGroup.vue'
import EChart from '@/components/ui/EChart.vue'
import { useOpenGroups } from '@/composables/modules/cnt/useOpenGroups'
import { useBackToList } from '@/composables/useBackToList'
import { usePageTitle } from '@/composables/usePageTitle'
import { chartsToPng } from '@/utils/chartImage'
import { downloadBlob } from '@/utils/download'
import { formatAmount, groupBy, toGrams } from '@/utils/nutrition'
import { COMPARISON_CHARTS, topNutrientsOption } from '@/utils/nutritionCharts'
import { error as showError } from '@/utils/sweetalert'

const SORTS = { desc: '含量由高到低', asc: '含量由低到高', none: '依名稱' }
/** 不是營養素，幾乎每種食材都是最多的，放進圖裡會看不到其他的 */
const NOT_NUTRIENTS = ['水分', '灰分']

const props = defineProps({ id: { type: Number, required: true } })

const backToList = useBackToList('cnt-nutrition')

const food = ref(null)
const errorMessage = ref('')
const canRetry = ref(false)
usePageTitle(() => food.value && `${food.value.name}的營養成分`)

async function load() {
  const { id } = props
  errorMessage.value = ''
  try {
    const found = await getFood(id)
    if (id !== props.id) return
    food.value = found
    opened.value = found.nutrients.slice(0, 1).map((nutrient) => nutrient.category)
  } catch (error) {
    if (id !== props.id) return
    errorMessage.value = errorText(error, '營養成分讀取失敗，請稍後再試')
    canRetry.value = error.response?.status !== 404
  }
}

// ---- 圖表 ----
const chartType = ref('bar')
const topCount = ref(10)
const energy = computed(() => food.value.nutrients.find((nutrient) => nutrient.name === '熱量' && nutrient.value !== null))
const topNutrients = computed(() =>
  food.value.nutrients
    .filter((nutrient) => nutrient.value > 0 && !NOT_NUTRIENTS.includes(nutrient.name))
    .map((nutrient) => ({ ...nutrient, grams: toGrams(nutrient.value, nutrient.unit) }))
    .filter((nutrient) => nutrient.grams !== null)
    .sort((a, b) => b.grams - a.grams)
    .slice(0, topCount.value),
)
/** 項目太少時雷達圖只是一個點或一條線 */
const canShowRadar = computed(() => topNutrients.value.length >= COMPARISON_CHARTS.radar.minAnalytes)
const shownChart = computed(() => (canShowRadar.value ? chartType.value : 'bar'))
const chartOption = computed(() => (topNutrients.value.length ? topNutrientsOption(shownChart.value, topNutrients.value) : null))
const chartTitle = computed(() => `${food.value.name}：每 100 公克含量最多的 ${topNutrients.value.length} 項營養素`)

const exporting = ref(false)
async function exportPng() {
  const { name, nameEn } = food.value
  exporting.value = true
  try {
    const image = await chartsToPng({
      title: name,
      notes: [nameEn, `每 100 公克含量最多的 ${topNutrients.value.length} 項營養素，不同單位換算成公克比較。資料來源：tHerd 營養資料庫`].filter(Boolean),
      panels: [{ option: chartOption.value, height: shownChart.value === 'radar' ? 480 : topNutrients.value.length * 36 + 60 }],
    })
    downloadBlob(image, `${name}_營養成分.png`)
  } catch {
    showError('圖片匯出失敗，請再試一次')
  } finally {
    exporting.value = false
  }
}

// ---- 分類清單 ----
/** 全部的分類，決定顏色；用篩選後的順序，搜尋時同一類會變色 */
const categories = computed(() => [...new Set(food.value.nutrients.map((nutrient) => nutrient.category))])
const keyword = ref('')
const sort = ref('desc')

const amountOf = (nutrient) => toGrams(nutrient.value, nutrient.unit) ?? nutrient.value
const COMPARE = {
  desc: (a, b) => amountOf(b) - amountOf(a),
  asc: (a, b) => amountOf(a) - amountOf(b),
}
/** 沒有資料的排在最後 */
function sortNutrients(items) {
  if (!COMPARE[sort.value]) return items
  const known = items.filter((item) => item.value !== null).sort(COMPARE[sort.value])
  return [...known, ...items.filter((item) => item.value === null)]
}

const groups = computed(() => {
  const text = keyword.value.toLowerCase()
  const shown = food.value.nutrients.filter((nutrient) => (text || nutrient.value !== 0) && `${nutrient.name} ${nutrient.category}`.toLowerCase().includes(text))
  return Array.from(groupBy(shown, (nutrient) => nutrient.category), ([name, items]) => ({ name, items: sortNutrients(items) }))
})
const { opened, isOpen, allOpen, toggle, toggleAll } = useOpenGroups(
  () => groups.value.map((group) => group.name),
  () => keyword.value !== '',
)

watch(
  () => props.id,
  () => {
    food.value = null
    keyword.value = ''
    load()
  },
  { immediate: true },
)
</script>

<style scoped>
.search {
  max-width: 240px;
}
</style>
