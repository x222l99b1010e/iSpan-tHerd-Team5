<!-- 桌機的主選單。手機與平板用 MobileMenu -->
<template>
  <nav class="main-navigation bg-white border-bottom d-none d-lg-block" aria-label="主選單" @keydown.esc="open = null" @mouseleave="closeSoon" @mouseenter="keepOpen">
    <ul class="nav nav-pills justify-content-center align-items-center flex-nowrap py-2">
      <li v-for="item in CATEGORIES" :key="item.productTypeId" class="nav-item">
        <button
          type="button"
          class="nav-link rounded-pill"
          :class="{ active: open === item.productTypeId }"
          :aria-expanded="open === item.productTypeId"
          aria-controls="mega-menu"
          @click="selectCategory(item)"
        >
          <img :src="item.icon" alt="" class="nav-icon" />
          {{ item.name }}
        </button>
      </li>
      <li class="nav-divider" aria-hidden="true"></li>
      <li class="nav-item" @mouseenter="showBrands">
        <router-link to="/brands" class="nav-link rounded-pill" :class="{ active: open === BRANDS }" @click="open = null">品牌 A-Z</router-link>
      </li>
      <li v-for="item in QUICK_LINKS" :key="item.name" class="nav-item">
        <router-link :to="item.to" class="nav-link rounded-pill" :class="{ active: isActive(item), highlight: item.highlight }" @click="open = null">{{ item.name }}</router-link>
      </li>
    </ul>

    <transition name="mega">
      <div v-if="open" id="mega-menu" class="mega-menu">
        <div v-if="failed" class="text-center text-danger p-3">
          選單讀取失敗
          <button type="button" class="btn btn-link btn-sm" @click="load">重新載入</button>
        </div>
        <div v-else-if="!content" class="text-center text-muted p-3">載入中…</div>

        <template v-else-if="open === BRANDS">
          <div class="row g-4">
            <div class="col-8">
              <h2 class="menu-title">熱門品牌</h2>
              <ul class="brand-columns list-unstyled mb-0">
                <li v-for="brand in content.top" :key="brand.brandId">
                  <router-link :to="toBrandSlug(brand.brandName, brand.brandId)" class="menu-link" @click="open = null">{{ brand.brandName }}</router-link>
                </li>
              </ul>
            </div>
            <div class="col-4 border-start ps-4">
              <h2 class="menu-title"><i class="bi bi-star-fill me-2"></i>推薦品牌</h2>
              <router-link
                v-for="brand in content.featured"
                :key="brand.brandId"
                :to="toBrandSlug(brand.brandName, brand.brandId)"
                class="recommended-brand"
                @click="open = null"
              >
                <i class="bi bi-award-fill text-warning me-2"></i>{{ brand.brandName }}
              </router-link>
            </div>
          </div>
        </template>

        <template v-else>
          <h2 class="menu-title">
            <router-link :to="categoryLink(current.slug, current.productTypeId)" class="menu-link" @click="open = null">
              全部{{ current.name }} <i class="bi bi-chevron-right small"></i>
            </router-link>
          </h2>
          <ul class="list-unstyled d-flex flex-wrap mb-0">
            <li v-for="child in content.children" :key="child.id" class="me-3">
              <router-link :to="categoryLink(child.slug, child.id)" class="menu-link" @click="open = null">{{ child.name }}</router-link>
            </li>
          </ul>
        </template>
      </div>
    </transition>
  </nav>
</template>

<script setup>
import { computed, onBeforeUnmount, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { getCategory } from '@/api/modules/prod/products'
import { getFeaturedBrands, getTopBrands } from '@/api/modules/sup/brands'
import { CATEGORIES, QUICK_LINKS, categoryLink } from '@/constants/navigation'
import { toBrandSlug } from '@/utils/supSlugify'

const BRANDS = 'brands'

const route = useRoute()
const router = useRouter()

/** 展開哪一個：分類編號、BRANDS，沒有展開時是 null */
const open = ref(null)
/** 讀過的選單留著，再打開時不用重讀 */
const loaded = ref({})
const failed = ref(false)
const content = computed(() => loaded.value[open.value])
const current = computed(() => CATEGORIES.find((item) => item.productTypeId === open.value))

async function load() {
  const key = open.value
  failed.value = false
  if (loaded.value[key]) return
  try {
    if (key === BRANDS) {
      const [top, featured] = await Promise.all([getTopBrands(20), getFeaturedBrands()])
      loaded.value[key] = { top, featured: featured.slice(0, 5) }
    } else {
      loaded.value[key] = await getCategory(key)
    }
  } catch {
    if (key === open.value) failed.value = true
  }
}

/** 按一下展開，再按一下進入分類頁 */
function selectCategory(item) {
  if (open.value === item.productTypeId) {
    open.value = null
    router.push(categoryLink(item.slug, item.productTypeId))
    return
  }
  open.value = item.productTypeId
  load()
}

function showBrands() {
  open.value = BRANDS
  load()
}

// 滑鼠暫時移出去時先等一下，移回來就不關
let timer
const keepOpen = () => clearTimeout(timer)
function closeSoon() {
  keepOpen()
  timer = setTimeout(() => (open.value = null), 250)
}
onBeforeUnmount(keepOpen)

function isActive({ to }) {
  const target = router.resolve(to)
  return target.query.badge ? route.query.badge === target.query.badge : !route.query.badge && route.path.startsWith(target.path)
}
</script>

<style scoped>
.main-navigation {
  position: relative;
  box-shadow: 0 2px 4px rgba(0, 0, 0, 0.1);
}
/* 全部排在同一行：字、圖示與間距跟著視窗寬度縮放，不換行 */
.nav-link {
  display: flex;
  align-items: center;
  gap: clamp(0.25rem, 0.5vw, 0.5rem);
  min-height: 52px;
  padding: 0.5rem clamp(0.25rem, 1vw - 0.5rem, 0.9rem);
  color: var(--main-color);
  font-size: clamp(0.9375rem, 0.5rem + 0.6vw, 1.15rem);
  font-weight: 500;
  white-space: nowrap;
  transition:
    color 0.3s ease,
    background-color 0.3s ease;
}
.nav-link:hover {
  background-color: #e8f5e8;
}
.nav-link.active {
  color: white;
  background-color: var(--main-color);
}
.nav-link.highlight:not(.active) {
  color: #dc3545;
  font-weight: 700;
}
.nav-icon {
  width: clamp(28px, 2.4vw - 1px, 40px);
  height: clamp(28px, 2.4vw - 1px, 40px);
  object-fit: contain;
}
.nav-divider {
  width: 1px;
  height: 24px;
  margin: 0 clamp(0.25rem, 0.5vw, 0.75rem);
  background-color: #dee2e6;
}
/* 只有字的連結矮一點，選到時的底色才不會變成圓形 */
.nav-divider ~ .nav-item .nav-link {
  min-height: 0;
  padding-top: 0.25rem;
  padding-bottom: 0.25rem;
}
/* 再窄就把圖示放到字的上面，才放得下 */
@media (max-width: 1199px) {
  .nav-link {
    flex-direction: column;
    justify-content: center;
    gap: 0.1rem;
    padding: 0.35rem 0.4rem;
  }
}

.mega-menu {
  position: absolute;
  top: 100%;
  left: 50%;
  transform: translateX(-50%);
  z-index: 1010;
  width: 80%;
  max-width: 1200px;
  min-width: 700px;
  max-height: 400px;
  padding: 1.5rem 2rem;
  overflow-y: auto;
  background: #fff;
  border-top: 3px solid rgb(77, 180, 193);
  border-radius: 12px;
  box-shadow: 0 8px 25px rgba(0, 0, 0, 0.15);
}
.menu-title {
  padding-bottom: 8px;
  margin-bottom: 10px;
  font-size: 1.1rem;
  font-weight: bold;
  color: var(--main-color);
  border-bottom: 1px solid #e0e0e0;
}
.menu-link {
  display: inline-block;
  padding: 0.3rem 0.5rem;
  color: #004d40;
  text-decoration: none;
  border-radius: 4px;
  transition: all 0.2s ease;
}
.menu-link:hover {
  color: var(--main-color);
  background-color: rgba(0, 112, 131, 0.07);
  text-decoration: underline;
}
.brand-columns {
  columns: 3;
}
.recommended-brand {
  display: block;
  margin-bottom: 0.6rem;
  padding: 0.6rem 1rem;
  color: #212529;
  text-decoration: none;
  background: linear-gradient(135deg, #f8f9fa 0%, #e9ecef 100%);
  border-radius: 8px;
  transition: all 0.3s ease;
}
.recommended-brand:hover {
  color: var(--main-color);
  background: linear-gradient(135deg, #e8f5e9 0%, #c8e6c9 100%);
  transform: translateX(5px);
}

.mega-enter-active,
.mega-leave-active {
  transition: opacity 0.2s ease;
}
.mega-enter-from,
.mega-leave-to {
  opacity: 0;
}
</style>
