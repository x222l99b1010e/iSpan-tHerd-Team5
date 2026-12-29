<!-- 品牌頁：橫幅、分類按鈕、品牌介紹與這個品牌的商品 -->
<template>
  <div class="container" :style="colorVars(color)">
    <div v-if="failText" class="text-center py-5">
      <p class="text-danger fs-5 mb-3">{{ failText }}</p>
      <button v-if="canRetry" type="button" class="btn btn-primary me-2" @click="loadBrand(brandId)">重新載入</button>
      <router-link to="/brands" class="btn" :class="canRetry ? 'btn-outline-primary' : 'btn-primary'">看所有品牌</router-link>
    </div>
    <p v-else-if="!brand" class="text-center text-muted fs-5 py-5">載入中…</p>
    <template v-else>
      <header class="d-flex align-items-center gap-3 mb-3">
        <h1 class="h2 page-title mb-0">{{ brand.brandName }}</h1>
        <BrandFavoriteButton :on="ids.has(brandId)" :brand-name="brand.brandName" @click="toggle(brandId)" />
      </header>

      <p v-if="brand.discountRate" class="discount">
        {{ brand.brandName }} 全館 {{ foldText(brand.discountRate) }}，到 {{ formatDate(brand.discountEnd) }} 為止
      </p>
      <BrandBanner v-if="brand.bannerUrl" class="mb-1" :url="brand.bannerUrl" :brand-name="brand.brandName" :link-url="brand.bannerLinkUrl" />
      <BrandButtons v-if="brand.buttons.length" :brand-id="brandId" :buttons="brand.buttons" />

      <div class="split-line my-4">
        <button type="button" class="btn btn-sm btn-primary" :aria-expanded="showMore" aria-controls="brand-more" @click="showMore = !showMore">
          {{ showMore ? '收起品牌介紹' : `了解更多關於 ${brand.brandName}` }}
        </button>
      </div>
      <div v-if="showMore" id="brand-more" class="d-grid gap-4 mb-4">
        <BrandStats :brand="brand" />
        <BrandBlock v-for="block in brand.blocks" :key="`${block.type}-${block.contentId}`" :title="block.title" :content="block.content" />
        <BrandHighlights v-if="brand.highlights.length" :highlights="brand.highlights" :image-url="brand.sideImageUrl" :brand-name="brand.brandName" />
      </div>

      <ProductList
        :products="products.items"
        :total="products.total"
        :page="products.page"
        :page-size="PAGE_SIZE"
        :loading="loadingProducts"
        :error-text="productsFailText"
        empty-text="這個品牌目前沒有上架的商品"
        @page-change="(target) => router.push({ query: { page: target } })"
        @retry="loadProducts"
      />
    </template>
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { errorText } from '@/api/http'
import { searchProducts } from '@/api/modules/prod/products'
import { getBrandPage } from '@/api/modules/sup/brands'
import ProductList from '@/components/modules/prod/list/ProductList.vue'
import BrandBanner from '@/components/modules/sup/brands/BrandBanner.vue'
import BrandBlock from '@/components/modules/sup/brands/BrandBlock.vue'
import BrandButtons from '@/components/modules/sup/brands/BrandButtons.vue'
import BrandFavoriteButton from '@/components/modules/sup/brands/BrandFavoriteButton.vue'
import BrandHighlights from '@/components/modules/sup/brands/BrandHighlights.vue'
import BrandStats from '@/components/modules/sup/brands/BrandStats.vue'
import { useFavoriteBrands } from '@/composables/modules/sup/useFavoriteBrands'
import { usePageTitle } from '@/composables/usePageTitle'
import { MAIN_RGB } from '@/constants/colors'
import { brandColor, colorVars } from '@/utils/brandColor'
import { formatDate } from '@/utils/dateFormat'
import { foldText } from '@/utils/productUtils'
import { pageOf } from '@/utils/routeQuery'

const PAGE_SIZE = 40

const route = useRoute()
const router = useRouter()
const brandId = computed(() => Number(route.params.brandId))
const page = computed(() => pageOf(route.query))
const { ids, toggle } = useFavoriteBrands()

const brand = ref(null)
usePageTitle(() => brand.value?.brandName)
const color = ref(MAIN_RGB)
const failText = ref('')
/** 品牌不存在時，重新載入也沒有用 */
const canRetry = ref(false)
const showMore = ref(false)

const NO_PRODUCTS = { items: [], total: 0, page: 1 }
const products = ref(NO_PRODUCTS)

async function loadBrand(id) {
  // 前一個品牌的顏色與商品不能留在新的品牌頁上
  brand.value = null
  color.value = MAIN_RGB
  products.value = NO_PRODUCTS
  failText.value = ''
  showMore.value = false
  try {
    const result = await getBrandPage(id)
    if (id !== brandId.value) return
    brand.value = result
    const picked = await brandColor(result.bannerUrl)
    if (id === brandId.value) color.value = picked
  } catch (err) {
    if (id !== brandId.value) return
    failText.value = errorText(err, '讀不到品牌，請稍後再試')
    canRetry.value = err.response?.status !== 404
  }
}

const loadingProducts = ref(false)
const productsFailText = ref('')
let latest = 0

async function loadProducts() {
  const current = ++latest
  loadingProducts.value = true
  productsFailText.value = ''
  try {
    const result = await searchProducts({ brandIds: [brandId.value], pageIndex: page.value, pageSize: PAGE_SIZE })
    if (current === latest) products.value = result
  } catch (err) {
    if (current === latest) productsFailText.value = errorText(err, '讀不到商品，請稍後再試')
  } finally {
    if (current === latest) loadingProducts.value = false
  }
}

// 離開這一頁時網址也會變，那時 brandId 是 NaN
watch(brandId, (id) => id && loadBrand(id), { immediate: true })
watch([brandId, page], ([id]) => id && loadProducts(), { immediate: true })
</script>

<style scoped>
.discount {
  padding: 0.5rem 1rem;
  margin-bottom: 12px;
  font-weight: 600;
  color: var(--brand-text);
  text-align: center;
  background: var(--brand-soft);
  border: 1px solid var(--brand);
  border-radius: var(--radius-sm);
}
.split-line {
  display: flex;
  align-items: center;
  gap: 1rem;
}
.split-line::before,
.split-line::after {
  flex: 1 1 auto;
  height: 1px;
  content: '';
  background: var(--hair);
}
</style>
