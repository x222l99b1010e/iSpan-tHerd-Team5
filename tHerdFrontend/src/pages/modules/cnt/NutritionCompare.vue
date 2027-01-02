<!-- 多項食材比較。按下開始比較後，選的食材與營養素會放進網址，可以把網址分享給別人 -->
<template>
  <div>
    <h1 class="h2 page-title">多項食材比較</h1>
    <p class="text-muted">選 {{ COMPARE_MIN_FOODS }} 到 {{ COMPARE_MAX_FOODS }} 種食材與想比較的營養素，用圖表看出差異。</p>

    <FoodPicker v-model="foods" :min="COMPARE_MIN_FOODS" :max="COMPARE_MAX_FOODS" class="mb-4" />
    <NutrientPicker v-model="analyteIds" :max="COMPARE_MAX_ANALYTES" class="mb-4" />

    <div class="text-center mb-4">
      <button type="button" class="btn btn-lg btn-primary px-5" :disabled="loading || missing !== ''" @click="start">{{ loading ? '分析中…' : '開始比較' }}</button>
      <p v-if="missing" class="small text-muted mt-2 mb-0">{{ missing }}</p>
    </div>

    <div ref="resultArea">
      <p v-if="errorMessage" class="text-danger text-center">{{ errorMessage }}</p>
      <ComparisonCharts v-else-if="comparison" :comparison="comparison" :class="{ 'opacity-50': loading }" />
    </div>
  </div>
</template>

<script setup>
import { computed, nextTick, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { errorText } from '@/api/http'
import { compareFoods } from '@/api/modules/cnt/nutrition'
import ComparisonCharts from '@/components/modules/cnt/nutrition/ComparisonCharts.vue'
import FoodPicker from '@/components/modules/cnt/nutrition/FoodPicker.vue'
import NutrientPicker from '@/components/modules/cnt/nutrition/NutrientPicker.vue'
import { COMPARE_MAX_ANALYTES, COMPARE_MAX_FOODS, COMPARE_MIN_FOODS } from '@/constants/nutrition'


const route = useRoute()
const router = useRouter()

/** 網址上用逗號隔開的編號 */
const idsOf = (text) => [...new Set(String(text ?? '').split(',').map(Number))].filter((id) => Number.isInteger(id) && id > 0)

const foods = ref([])
const analyteIds = ref(idsOf(route.query.nutrients).slice(0, COMPARE_MAX_ANALYTES))
const missing = computed(() => {
  if (foods.value.length < COMPARE_MIN_FOODS) return `請至少選 ${COMPARE_MIN_FOODS} 種食材`
  return analyteIds.value.length ? '' : '請至少勾選 1 種營養素'
})

const comparison = ref(null)
const loading = ref(false)
const errorMessage = ref('')
const resultArea = ref(null)
let latest = 0

function start() {
  const query = { foods: foods.value.map((food) => food.sampleId).join(','), nutrients: analyteIds.value.join(',') }
  if (query.foods === route.query.foods && query.nutrients === route.query.nutrients) compare()
  else router.push({ query })
}

async function compare() {
  const current = ++latest
  const sampleIds = idsOf(route.query.foods).slice(0, COMPARE_MAX_FOODS)
  const nutrients = idsOf(route.query.nutrients).slice(0, COMPARE_MAX_ANALYTES)
  errorMessage.value = ''
  if (sampleIds.length < COMPARE_MIN_FOODS || !nutrients.length) {
    comparison.value = null
    loading.value = false
    return
  }

  loading.value = true
  try {
    const result = await compareFoods(sampleIds, nutrients)
    if (current !== latest) return
    comparison.value = result
    foods.value = result.foods
    analyteIds.value = result.analytes.map((analyte) => analyte.analyteId)
    await nextTick()
    resultArea.value?.scrollIntoView({ behavior: 'smooth' })
  } catch (error) {
    if (current === latest) errorMessage.value = errorText(error, '比較資料讀取失敗，請稍後再試')
  } finally {
    if (current === latest) loading.value = false
  }
}
watch(() => [route.query.foods, route.query.nutrients], compare, { immediate: true })
</script>
