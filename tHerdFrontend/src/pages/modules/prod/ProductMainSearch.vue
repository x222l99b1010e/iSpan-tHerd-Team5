<!-- 商品搜尋、分類與標籤（特價、新品、試用）共用這一頁。條件都在網址上 -->
<template>
  <div v-if="categoryMissing" class="container text-center py-5">
    <i class="bi bi-grid display-4 text-muted"></i>
    <h1 class="h4 mt-3">找不到這個分類</h1>
    <router-link :to="{ name: 'product-main-search' }" class="btn btn-primary mt-3">看所有商品</router-link>
  </div>

  <div v-else class="container-fluid search-page py-3">
    <div class="row g-4">
      <div class="col-lg-3">
        <ProductSidebar :filters="filters" @apply="applyFilters" />
      </div>

      <div class="col-lg-9">
        <div v-if="banner" class="banner rounded-3 mb-4" :class="banner.color">
          <i class="bi" :class="banner.icon"></i>
          <h1 class="h2 fw-bold mb-0">{{ banner.title }}</h1>
        </div>
        <h1 v-else class="h2 page-title mb-4">{{ title }}</h1>
        <nav v-if="category && (category.parent || category.children.length)" class="d-flex flex-wrap gap-2 mb-4" aria-label="相關分類">
          <router-link v-if="category.parent" :to="categoryLink(category.parent.slug)" class="btn btn-sm btn-primary">
            <i class="bi bi-arrow-up"></i> {{ category.parent.name }}
          </router-link>
          <router-link v-for="child in category.children" :key="child.id" :to="categoryLink(child.slug)" class="btn btn-sm btn-outline-primary">{{ child.name }}</router-link>
        </nav>

        <div class="d-flex justify-content-between align-items-center gap-2 flex-wrap">
          <button type="button" class="btn btn-outline-primary btn-sm d-lg-none" data-bs-toggle="offcanvas" data-bs-target="#product-filter">
            <i class="bi bi-funnel me-1"></i>篩選<span v-if="filterCount">（{{ filterCount }}）</span>
          </button>
          <div class="text-muted small">{{ rangeText }}</div>
          <div class="d-flex align-items-center">
            <label for="product-sort" class="me-2 text-muted small text-nowrap">排序方式</label>
            <select id="product-sort" class="form-select form-select-sm" :value="sort.value" @change="navigate({ sort: $event.target.value })">
              <option v-for="option in SORTS" :key="option.value" :value="option.value">{{ option.label }}</option>
            </select>
          </div>
        </div>

        <ProductList
          :products="result.items"
          :total="result.total"
          :page="result.page"
          :page-size="PAGE_SIZE"
          :loading="loading"
          :error-text="failText"
          @page-change="(target) => navigate({ page: target })"
          @retry="load"
        />
      </div>
    </div>
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { errorText } from '@/api/http'
import { getCategory, searchProducts } from '@/api/modules/prod/products'
import ProductList from '@/components/modules/prod/list/ProductList.vue'
import ProductSidebar from '@/components/modules/prod/productFilters/ProductSidebar.vue'
import { usePageTitle } from '@/composables/usePageTitle'
import { categoryLink } from '@/constants/navigation'
import { PRODUCT_BADGES } from '@/constants/productBadges'
import { countFilters, readFilters, toQuery } from '@/utils/productFilters'
import { pageOf } from '@/utils/routeQuery'

const PAGE_SIZE = 40
const ROUTES = ['product-main-search', 'product-type-search']
const SORTS = [
  { value: 'newest', label: '最新上架', sortBy: 'newest', sortDesc: true },
  { value: 'price-asc', label: '價格：低 → 高', sortBy: 'price', sortDesc: false },
  { value: 'price-desc', label: '價格：高 → 低', sortBy: 'price', sortDesc: true },
  { value: 'rating', label: '評分：高 → 低', sortBy: 'rating', sortDesc: true },
  { value: 'name-asc', label: '商品名稱 A→Z', sortBy: 'name', sortDesc: false },
  { value: 'name-desc', label: '商品名稱 Z→A', sortBy: 'name', sortDesc: true },
  { value: 'brand-asc', label: '品牌名稱 A→Z', sortBy: 'brand', sortDesc: false },
  { value: 'brand-desc', label: '品牌名稱 Z→A', sortBy: 'brand', sortDesc: true },
]

const route = useRoute()
const router = useRouter()

const keyword = computed(() => String(route.query.q ?? '').trim())
const productTypeId = computed(() => Number(/(\d+)$/.exec(route.params.slug ?? '')?.[1]) || null)
const page = computed(() => pageOf(route.query))
const sort = computed(() => SORTS.find((option) => option.value === route.query.sort) ?? SORTS[0])
const filters = computed(() => readFilters(route.query))
const filterCount = computed(() => countFilters(filters.value))
const banner = computed(() => PRODUCT_BADGES[route.query.badge])

/** 目前的分類，連同上一層與下一層 */
const category = ref(null)
/** 分類編號不存在，或已經停用 */
const categoryMissing = ref(false)
const title = computed(() => {
  if (categoryMissing.value) return '找不到這個分類'
  if (route.name === 'product-type-search') return category.value?.name ?? '商品分類'
  return keyword.value ? `搜尋「${keyword.value}」` : '所有商品'
})

// 離開這一頁時路由先換掉，不要把下一頁的標題蓋回來
usePageTitle(() => ROUTES.includes(route.name) && (banner.value?.title ?? title.value))

/** 換條件時回到第一頁 */
const navigate = (changes) => router.push({ query: { ...route.query, page: undefined, ...changes } })
const applyFilters = (changed) => navigate(toQuery(changed))

// 頁碼用後端回的：網址上的頁碼超過最後一頁時，後端給的是最後一頁
const EMPTY = { items: [], total: 0, page: 1 }
const result = ref(EMPTY)
const loading = ref(false)
const failText = ref('')
const rangeText = computed(() => {
  const { items, total, page: shown } = result.value
  if (!items.length) return ''
  const start = (shown - 1) * PAGE_SIZE + 1
  return `共 ${total} 項結果中的第 ${start}–${start + items.length - 1} 項`
})

let latest = 0
async function load() {
  const current = ++latest
  loading.value = true
  failText.value = ''
  const { brandIds, minPrice, maxPrice, rating, attributes } = filters.value
  try {
    const found = await searchProducts({
      pageIndex: page.value,
      pageSize: PAGE_SIZE,
      keyword: keyword.value,
      productTypeId: productTypeId.value,
      badge: route.query.badge,
      brandIds,
      minPrice,
      maxPrice,
      rating,
      attributeFilters: attributes,
      sortBy: sort.value.sortBy,
      sortDesc: sort.value.sortDesc,
    })
    if (current === latest) result.value = found
  } catch (err) {
    if (current !== latest) return
    result.value = EMPTY
    failText.value = errorText(err, '讀不到商品，請稍後再試')
  } finally {
    if (current === latest) loading.value = false
  }
}

watch(
  () => route.fullPath,
  () => {
    if (ROUTES.includes(route.name)) load()
  },
  { immediate: true },
)

watch(
  productTypeId,
  async (id) => {
    category.value = null
    categoryMissing.value = false
    if (!id) return
    try {
      const found = await getCategory(id)
      if (id === productTypeId.value) category.value = found
    } catch (err) {
      // 其他錯誤只影響標題與分類連結，商品清單照樣顯示
      if (id === productTypeId.value) categoryMissing.value = err.response?.status === 404
    }
  },
  { immediate: true },
)
</script>

<style scoped>
.search-page {
  max-width: 1500px;
}
.banner {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 1rem;
  min-height: 140px;
  color: #fff;
  font-size: 2.5rem;
}
.banner.red {
  background: linear-gradient(120deg, #a61e2d, #dc3545);
}
.banner.coral {
  background: linear-gradient(120deg, #a5341b, #d9572f);
}
.banner.blue {
  background: linear-gradient(120deg, #1d4f97, #3b7ddb);
}
.banner.green {
  background: linear-gradient(120deg, #155c27, #25873c);
}
</style>
