<!-- 食材營養資料庫。查詢條件都放在網址上 -->
<template>
  <div>
    <h1 class="h2 page-title">單項食材分析</h1>
    <p class="text-muted">查詢一種食材每 100 公克的營養成分。</p>

    <form class="panel p-3 mb-3" role="search" @submit.prevent="go({})">
      <div class="row g-2 align-items-end">
        <div class="col-12 col-md">
          <label for="food-keyword" class="form-label small mb-1">食材名稱</label>
          <input id="food-keyword" v-model="input" type="search" class="form-control" placeholder="例如：小麥、牛肉、豆腐" maxlength="100" />
        </div>
        <div class="col-6 col-md-3">
          <label for="food-category" class="form-label small mb-1">分類</label>
          <select id="food-category" class="form-select" :value="filters.categoryId ?? ''" @change="go({ categoryId: Number($event.target.value) || null })">
            <option value="">全部分類</option>
            <option v-for="category in categories" :key="category.id" :value="category.id">{{ category.name }}</option>
          </select>
        </div>
        <div class="col-6 col-md-3">
          <label for="food-sort" class="form-label small mb-1">排序</label>
          <select id="food-sort" class="form-select" :value="filters.sort" @change="go({ sort: $event.target.value })">
            <option v-for="(text, value) in SORTS" :key="value" :value="value">{{ text }}</option>
            <optgroup v-if="sortAnalytes.length" label="每 100 克含量由高到低">
              <option v-for="analyte in sortAnalytes" :key="analyte.analyteId" :value="`${ANALYTE_SORT}${analyte.analyteId}`">{{ analyte.name }}</option>
            </optgroup>
          </select>
        </div>
        <div class="col-12 col-md-auto d-flex gap-2 text-nowrap">
          <button class="btn btn-primary flex-fill">搜尋</button>
          <button type="button" class="btn btn-outline-secondary flex-fill" @click="go({ keyword: '', categoryId: null, sort: 'name' })">清除</button>
        </div>
      </div>
    </form>

    <div v-if="errorText" class="text-center py-5">
      <p class="text-danger">{{ errorText }}</p>
      <button type="button" class="btn btn-primary" @click="load(filters.page)">重新載入</button>
    </div>
    <template v-else>
      <div class="d-flex justify-content-between align-items-center mb-2" data-paged-list>
        <span class="text-muted">共 {{ paged.total.toLocaleString() }} 種食材</span>
        <label class="d-flex align-items-center gap-2 text-muted text-nowrap">
          每頁
          <select class="form-select form-select-sm" :value="filters.pageSize" @change="go({ pageSize: Number($event.target.value) })">
            <option v-for="size in PAGE_SIZES" :key="size" :value="size">{{ size }}</option>
          </select>
        </label>
      </div>
      <div class="table-responsive border rounded-3">
        <table class="table table-striped table-hover align-middle mb-0" :class="{ 'opacity-50': loading }">
          <thead class="food-head">
            <tr>
              <th scope="col">食材名稱</th>
              <th scope="col" class="d-none d-sm-table-cell">分類</th>
              <th scope="col" class="d-none d-md-table-cell">別名</th>
              <th v-if="sortedAnalyte" scope="col" class="text-end">{{ sortedAnalyte.name }}</th>
              <th scope="col"><span class="visually-hidden">操作</span></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="food in paged.items" :key="food.sampleId">
              <td>
                {{ food.name }}
                <small v-if="food.nameEn" class="d-block text-muted">{{ food.nameEn }}</small>
                <small class="d-sm-none text-muted">{{ food.categoryName }}</small>
              </td>
              <td class="d-none d-sm-table-cell">{{ food.categoryName }}</td>
              <td class="d-none d-md-table-cell">{{ food.aliasName }}</td>
              <td v-if="sortedAnalyte" class="text-end text-nowrap">{{ formatAmount(food.nutrientValue, sortedAnalyte.unit) }}</td>
              <td class="text-end">
                <router-link :to="{ name: 'cnt-nutrition-detail', params: { id: food.sampleId } }" class="btn btn-sm btn-outline-primary px-3 text-nowrap" :aria-label="`查看${food.name}的營養成分`">查看</router-link>
              </td>
            </tr>
            <tr v-if="!paged.items.length">
              <td colspan="5" class="text-center text-muted py-5">{{ loading ? '載入中…' : '找不到符合的食材，試試其他關鍵字或分類' }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <PagerBar :page="paged.page" :page-size="paged.pageSize" :total="paged.total" :disabled="loading" @change="go({ page: $event })" />
    </template>
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { getAnalytes, getFoodCategories } from '@/api/modules/cnt/nutrition'
import PagerBar from '@/components/ui/PagerBar.vue'
import { usePagedList } from '@/composables/usePagedList'
import { formatAmount } from '@/utils/nutrition'

const SORTS = { name: '名稱', category: '分類' }
/** 依營養素排序時，排序的值是「analyte-編號」 */
const ANALYTE_SORT = 'analyte-'
const analyteOf = (sort) => (sort.startsWith(ANALYTE_SORT) && Number(sort.slice(ANALYTE_SORT.length))) || null
const PAGE_SIZES = [12, 24, 48, 100]
const DEFAULTS = { keyword: '', categoryId: null, sort: 'name', pageSize: 24, page: 1 }

const route = useRoute()
const router = useRouter()

const filters = computed(() => {
  const { q, categoryId, size, page } = route.query
  const sort = String(route.query.sort ?? '')
  return {
    keyword: String(q ?? ''),
    categoryId: Number(categoryId) || null,
    sort: Object.hasOwn(SORTS, sort) || analyteOf(sort) ? sort : DEFAULTS.sort,
    pageSize: PAGE_SIZES.includes(Number(size)) ? Number(size) : DEFAULTS.pageSize,
    page: Number(page) || 1,
  }
})
const analyteId = computed(() => analyteOf(filters.value.sort))

/** 條件改變時從第一頁開始，打好還沒按搜尋的關鍵字一起帶上；和預設一樣的不放進網址 */
function go(changes) {
  const next = { ...filters.value, ...(changes.page ? {} : { keyword: input.value.trim(), page: 1 }), ...changes }
  const changed = (key) => (next[key] === DEFAULTS[key] ? undefined : next[key])
  router.push({ query: { q: changed('keyword'), categoryId: changed('categoryId'), sort: changed('sort'), size: changed('pageSize'), page: changed('page') } })
}

const input = ref('')
watch(
  () => filters.value.keyword,
  (keyword) => (input.value = keyword),
  { immediate: true },
)

const { paged, loading, errorText, load } = usePagedList(
  '/cnt/nutrition/foods',
  () => ({
    pageSize: filters.value.pageSize,
    keyword: filters.value.keyword || undefined,
    categoryId: filters.value.categoryId ?? undefined,
    ...(analyteId.value ? { analyteId: analyteId.value } : { sort: filters.value.sort }),
  }),
  '食材讀取失敗',
)
watch(filters, ({ page }) => load(page), { immediate: true })

// 選單讀不到時仍然可以用關鍵字查
const categories = ref([])
const analytes = ref([])
getFoodCategories().then((list) => (categories.value = list), () => {})
getAnalytes().then((list) => (analytes.value = list), () => {})
const sortedAnalyte = computed(() => analytes.value.find((analyte) => analyte.analyteId === analyteId.value))
const sortAnalytes = computed(() => analytes.value.filter((analyte) => analyte.isCommon || analyte === sortedAnalyte.value))
</script>

<style scoped>
.food-head {
  --bs-table-bg: var(--main-color-dark);
  --bs-table-color: #fff;
}
</style>
