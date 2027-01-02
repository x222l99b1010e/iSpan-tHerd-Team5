<!-- 商品頁：圖片、規格、購買、說明與評價 -->
<template>
  <div class="product-detail-page">
    <div v-if="notFound" class="container text-center py-5">
      <i class="bi bi-box-seam display-4 text-muted"></i>
      <h1 class="h4 mt-3">這個商品不存在或已經下架</h1>
      <router-link :to="{ name: 'product-main-search' }" class="btn btn-primary mt-3">看看其他商品</router-link>
    </div>

    <div v-else-if="failText" class="container text-center py-5">
      <p class="text-danger mb-3">{{ failText }}</p>
      <button type="button" class="btn btn-primary" @click="load">重新載入</button>
    </div>

    <template v-else-if="product">
      <PageBreadcrumb :items="breadcrumbs" />
      <div class="container py-4">
        <div class="row">
          <div class="col-lg-5 mb-4">
            <ProductImageGallery :key="product.productId" :images="product.images" :product-name="product.productName" />
          </div>
          <div class="col-lg-7">
            <div class="row">
              <div class="col-xl-7 mb-4">
                <ProductInfo v-model:sku="sku" :product="product" @show-reviews="showReviews" />
              </div>
              <div class="col-xl-5">
                <ProductPurchaseCard
                  :key="sku?.skuId"
                  :sku="sku"
                  :brand-rate="product.brandDiscountRate"
                  :reactions="reactions"
                  :busy="busy"
                  :adding="adding"
                  @add-to-cart="(qty) => addToCart(sku.skuId, cartName, qty)"
                  @favorite="react(setFavorite, 'isFavorited', ['已加入我的收藏', '已取消收藏'])"
                  @like="react(setLike, 'isLiked', ['已按讚', '已收回讚'])"
                />
              </div>
            </div>
          </div>
        </div>

        <div ref="tabs" class="mt-5">
          <ProductTabs v-model:tab="tab" :product="product" @reviewed="refresh" />
        </div>
      </div>
      <RecentlyViewedHero class="mt-4" :exclude="product.productId" />
    </template>

    <div v-else class="text-center text-muted py-5">載入中…</div>
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { errorText } from '@/api/http'
import { getProduct, getReactions, setFavorite, setLike } from '@/api/modules/prod/products'
import PageBreadcrumb from '@/components/ui/PageBreadcrumb.vue'
import ProductImageGallery from '@/components/modules/prod/detail/ProductImageGallery.vue'
import ProductInfo from '@/components/modules/prod/detail/ProductInfo.vue'
import ProductPurchaseCard from '@/components/modules/prod/detail/ProductPurchaseCard.vue'
import ProductTabs from '@/components/modules/prod/detail/ProductTabs.vue'
import RecentlyViewedHero from '@/components/modules/prod/list/RecentlyViewedHero.vue'
import { useAddToCart } from '@/composables/modules/prod/useAddToCart'
import { usePageTitle } from '@/composables/usePageTitle'
import { useSignInLinks } from '@/composables/useSignInLinks'
import { useAuthStore } from '@/stores/auth'
import { addRecentlyViewed } from '@/utils/recentlyViewed'
import { toBrandSlug } from '@/utils/supSlugify'
import { error as showError, toast } from '@/utils/sweetalert'

const route = useRoute()
const { signIn } = useSignInLinks()
const router = useRouter()
const auth = useAuthStore()
const { adding, addToCart } = useAddToCart()

const product = ref(null)
const sku = ref(null)
/** 加入購物車的訊息用的名稱，有好幾種規格時寫出是哪一種 */
const cartName = computed(() => (product.value.skus.length > 1 ? `${product.value.productName}（${sku.value.optionName}）` : product.value.productName))
const reactions = ref(null)
const notFound = ref(false)
const failText = ref('')

usePageTitle(() => product.value?.productName)
const breadcrumbs = computed(() => [
  { name: '首頁', path: '/' },
  { name: '品牌 A-Z', path: '/brands' },
  { name: product.value.brandName, path: product.value.isBrandActive ? toBrandSlug(product.value.brandName, product.value.brandId) : null },
  { name: product.value.productName },
])

const findSku = ({ skus }, skuId) => skus.find((item) => item.skuId === skuId) ?? null

let latest = 0
async function load() {
  const current = ++latest
  const { id } = route.params
  product.value = null
  reactions.value = null
  notFound.value = false
  failText.value = ''
  tab.value = 'description'
  try {
    const found = await getProduct(id)
    if (current !== latest) return
    product.value = found
    sku.value = findSku(found, found.mainSkuId)
    addRecentlyViewed(found.productId)
  } catch (err) {
    if (current !== latest) return
    if (err.response?.status === 404) notFound.value = true
    else failText.value = errorText(err, '讀不到商品，請稍後再試')
    return
  }
  loadReactions(id)
}

async function loadReactions(id) {
  try {
    const found = await getReactions(id)
    if (id === route.params.id) reactions.value = found
  } catch {
    // 收藏數與按讚數讀不到時不顯示數字，不影響購買；按收藏或按讚時會再讀一次
  }
}

/** 送出評價後更新評價與星等，留在原本的位置 */
async function refresh() {
  try {
    const found = await getProduct(product.value.productId)
    if (found.productId !== product.value?.productId) return
    product.value = found
    // 選好的規格留著，價格與庫存換成最新的
    sku.value = findSku(found, sku.value?.skuId) ?? findSku(found, found.mainSkuId)
  } catch {
    // 評價已經送出，重新整理後就看得到
  }
}

const busy = ref(false)
async function react(send, field, [onText, offText]) {
  if (!auth.isAuthenticated) return router.push(signIn.value)
  if (busy.value) return

  busy.value = true
  const { productId } = product.value
  try {
    if (!reactions.value) await loadReactions(route.params.id)
    if (!reactions.value) return showError('讀不到收藏與按讚的狀態，請稍後再試')
    const updated = await send(productId, !reactions.value[field])
    if (productId === product.value?.productId) reactions.value = updated
    toast(updated[field] ? onText : offText, updated[field] ? 'success' : 'info')
  } catch (err) {
    showError(errorText(err))
  } finally {
    busy.value = false
  }
}

const tab = ref('description')
const tabs = ref(null)
function showReviews() {
  tab.value = 'reviews'
  tabs.value.scrollIntoView({ behavior: 'smooth' })
}

watch(
  () => route.params.id,
  () => {
    if (route.name === 'product-detail') load()
  },
  { immediate: true },
)
</script>

<style scoped>
.product-detail-page {
  min-height: 100vh;
}
</style>
