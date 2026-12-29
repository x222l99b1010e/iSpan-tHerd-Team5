<!-- 選要比較的食材：v-model 是 [{ sampleId, name }]，由後端搜尋，一次列出一頁 -->
<template>
  <section class="panel p-4">
    <h2 class="h4 main-color-green-text">選擇要比較的食材</h2>
    <div class="row g-2">
      <div class="col-12 col-md-6">
        <input v-model.trim="keyword" type="search" class="form-control" placeholder="輸入食材名稱，例如：雞胸、牛奶" aria-label="搜尋食材" maxlength="100" @focus="open = true" />
      </div>
      <div class="col-7 col-md-4">
        <select v-model="categoryId" class="form-select" aria-label="食材分類" @change="open = true">
          <option :value="null">全部分類</option>
          <option v-for="category in categories" :key="category.id" :value="category.id">{{ category.name }}</option>
        </select>
      </div>
      <div class="col-5 col-md-2">
        <button type="button" class="btn btn-outline-primary w-100 text-nowrap" :aria-expanded="open" @click="open = !open">
          <i class="bi" :class="open ? 'bi-chevron-up' : 'bi-list-ul'"></i> {{ open ? '收起清單' : '瀏覽食材' }}
        </button>
      </div>
    </div>

    <div v-if="open" class="results border rounded bg-light mt-3 px-3">
      <p v-if="errorMessage" class="text-center py-3 mb-0">
        <span class="text-danger me-2">{{ errorMessage }}</span>
        <button type="button" class="btn btn-sm btn-primary" @click="search(1)">重試</button>
      </p>
      <template v-else>
        <div v-for="food in foods" :key="food.sampleId" class="d-flex justify-content-between align-items-center gap-2 py-2 border-bottom">
          <span>
            {{ food.name }} <small class="text-muted">{{ food.categoryName }}</small>
          </span>
          <button v-if="isPicked(food)" type="button" class="btn btn-sm btn-outline-danger px-3 text-nowrap" @click="remove(food.sampleId)">移除</button>
          <button v-else type="button" class="btn btn-sm btn-outline-primary px-3 text-nowrap" :disabled="picked.length >= max" @click="add(food)">加入</button>
        </div>
        <p v-if="!foods.length" class="text-center text-muted py-3 mb-0">{{ loading ? '載入中…' : '找不到符合的食材' }}</p>
        <button v-else-if="foods.length < total" type="button" class="btn btn-sm btn-outline-primary w-100 my-2" :disabled="loading" @click="search(page + 1)">
          {{ loading ? '載入中…' : `載入更多（已列出 ${foods.length} / ${total.toLocaleString()} 種）` }}
        </button>
      </template>
    </div>

    <div class="d-flex flex-wrap align-items-center gap-2 mt-3">
      <strong>已選 {{ picked.length }} / {{ max }} 種：</strong>
      <span v-for="food in picked" :key="food.sampleId" class="badge rounded-pill bg-light border text-dark d-inline-flex align-items-center gap-2 fs-6 fw-normal text-wrap text-start">
        {{ food.name }}
        <button type="button" class="btn-close remove" :aria-label="`移除${food.name}`" @click="remove(food.sampleId)"></button>
      </span>
      <span v-if="!picked.length" class="text-muted">還沒有選，請選 {{ min }} 到 {{ max }} 種</span>
      <button v-else type="button" class="btn btn-sm btn-outline-secondary" @click="picked = []"><i class="bi bi-x-lg"></i> 清空</button>
    </div>
  </section>
</template>

<script setup>
import { onBeforeUnmount, ref, watch } from 'vue'
import { errorText } from '@/api/http'
import { getFoodCategories, searchFoods } from '@/api/modules/cnt/nutrition'

const PAGE_SIZE = 30
const TYPING_DELAY = 300

const picked = defineModel({ type: Array, required: true })
defineProps({
  min: { type: Number, required: true },
  max: { type: Number, required: true },
})

const isPicked = (food) => picked.value.some(({ sampleId }) => sampleId === food.sampleId)
const add = ({ sampleId, name }) => (picked.value = [...picked.value, { sampleId, name }])
const remove = (id) => (picked.value = picked.value.filter(({ sampleId }) => sampleId !== id))

const open = ref(false)
const keyword = ref('')
const categoryId = ref(null)
const categories = ref([])
getFoodCategories().then((list) => (categories.value = list), () => {})

const foods = ref([])
const total = ref(0)
const page = ref(0)
const loading = ref(false)
const errorMessage = ref('')
let latest = 0

/** 第一頁換掉清單，之後的接在後面；打字太快時只用最後一次的結果 */
async function search(target) {
  const current = ++latest
  loading.value = true
  errorMessage.value = ''
  try {
    const found = await searchFoods({ keyword: keyword.value || undefined, categoryId: categoryId.value ?? undefined, sort: 'match', page: target, pageSize: PAGE_SIZE })
    if (current !== latest) return
    foods.value = target === 1 ? found.items : [...foods.value, ...found.items]
    total.value = found.total
    page.value = found.page
  } catch (error) {
    if (current === latest) errorMessage.value = errorText(error, '食材讀取失敗')
  } finally {
    if (current === latest) loading.value = false
  }
}

let timer = 0
watch([keyword, categoryId], () => {
  clearTimeout(timer)
  timer = setTimeout(() => search(1), TYPING_DELAY)
})
watch(open, (isOpen) => {
  if (isOpen && !page.value) search(1)
})
onBeforeUnmount(() => clearTimeout(timer))
</script>

<style scoped>
.results {
  max-height: 300px;
  overflow-y: auto;
}
.remove {
  width: 0.5em;
  height: 0.5em;
  padding: 0.5em; /* 圖示不變，可以按的範圍加大到 24px */
}
</style>
