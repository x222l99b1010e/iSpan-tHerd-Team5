<!-- 品牌頁：橫幅、分類按鈕、品牌介紹與這個品牌的商品 -->
<template>
  <div class="container brand-page" :style="colorVars(color)">
    <div v-if="failText" class="text-center py-5">
      <p class="text-danger fs-5 mb-3">{{ failText }}</p>
      <router-link to="/brands" class="btn main-color-green">看所有品牌</router-link>
    </div>
    <p v-else-if="!brand" class="text-center text-muted fs-5 py-5">載入中…</p>
    <template v-else>
      <header class="d-flex align-items-center gap-3 mb-3">
        <h1 class="h3 fw-bold mb-0">{{ brand.brandName }}</h1>
        <BrandFavoriteButton :on="ids.has(brandId)" :brand-name="brand.brandName" @click="toggle(brandId)" />
      </header>

      <p v-if="brand.discountRate" class="discount">
        {{ brand.brandName }} 全館 {{ foldText(brand.discountRate) }}，到 {{ formatDate(brand.discountEnd) }} 為止
      </p>
      <BrandBanner v-if="brand.bannerUrl" class="mb-1" :url="brand.bannerUrl" :brand-name="brand.brandName" :link-url="brand.bannerLinkUrl" />
      <BrandButtons v-if="brand.buttons.length" :brand-id="brandId" :buttons="brand.buttons" />

      <div class="split-line my-4">
        <button type="button" class="btn btn-sm main-color-green" :aria-expanded="showMore" aria-controls="brand-more" @click="showMore = !showMore">
          {{ showMore ? '收起品牌介紹' : `了解更多關於 ${brand.brandName}` }}
        </button>
      </div>
      <div v-show="showMore" id="brand-more" class="d-grid gap-4 mb-4">
        <BrandStats :brand="brand" />
        <BrandBlock v-for="block in brand.blocks" :key="`${block.type}-${block.contentId}`" :title="block.title" :content="block.content" />
        <BrandHighlights v-if="brand.highlights.length" :highlights="brand.highlights" :images="brand.sideImages" :brand-name="brand.brandName" />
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
import { brandColor, colorVars } from '@/utils/brandColor'
import { formatDate } from '@/utils/dateFormat'
import { foldText } from '@/utils/productUtils'

const PAGE_SIZE = 40

const route = useRoute()
const router = useRouter()
const brandId = computed(() => Number(route.params.brandId))
const page = computed(() => Math.max(1, Number.parseInt(route.query.page, 10) || 1))
const { ids, toggle } = useFavoriteBrands()

const brand = ref(null)
usePageTitle(() => brand.value?.brandName)
const color = ref([0, 112, 131])
const failText = ref('')
const showMore = ref(false)

async function loadBrand(id) {
  brand.value = null
  failText.value = ''
  showMore.value = false
  try {
    const result = await getBrandPage(id)
    if (id !== brandId.value) return
    brand.value = result
    const picked = await brandColor(result.bannerUrl)
    if (id === brandId.value) color.value = picked
  } catch (err) {
    if (id === brandId.value) failText.value = errorText(err, '讀不到品牌，請稍後再試')
  }
}

const products = ref({ items: [], total: 0, page: 1 })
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
.brand-page {
  max-width: 1200px;
}
.discount {
  padding: 0.5rem 1rem;
  margin-bottom: 12px;
  font-weight: 600;
  color: var(--brand-text);
  text-align: center;
  background: var(--brand-soft);
  border: 1px solid var(--brand);
  border-radius: 4px;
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
  background: #e9ecef;
}
</style>
