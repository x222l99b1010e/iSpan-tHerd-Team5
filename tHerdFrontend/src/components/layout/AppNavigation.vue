<!-- 桌機的主選單。手機與平板用 MobileMenu -->
<template>
  <nav class="main-navigation d-none d-lg-block" aria-label="主選單" @keydown.esc="closeByKey" @focusout="closeWhenLeft" @mouseleave="closeSoon" @mouseenter="keepOpen">
    <ul class="nav justify-content-center align-items-stretch flex-nowrap">
      <li v-for="item in CATEGORIES" :key="item.productTypeId" class="nav-item">
        <button
          type="button"
          class="nav-link"
          :class="{ active: open === item.productTypeId }"
          :aria-expanded="open === item.productTypeId"
          :aria-controls="open === item.productTypeId ? 'mega-menu' : null"
          @click="selectCategory(item, $event)"
        >
          <img :src="item.icon" alt="" class="nav-icon" />
          {{ item.name }}
        </button>
      </li>
      <li class="nav-divider" aria-hidden="true"></li>
      <li class="nav-item" @mouseenter="showBrands">
        <router-link to="/brands" class="nav-link" :class="{ active: open === BRANDS }" @click="open = null">品牌 A-Z</router-link>
      </li>
      <li v-for="item in QUICK_LINKS" :key="item.name" class="nav-item">
        <router-link :to="item.to" class="nav-link" :class="{ active: isActive(item), highlight: item.highlight }" @click="open = null">{{ item.name }}</router-link>
      </li>
    </ul>

    <transition name="mega">
      <div v-if="open" id="mega-menu" ref="menu" class="mega-menu">
        <div v-if="failed" class="text-center text-danger p-3">
          選單讀取失敗
          <button type="button" class="btn btn-sm btn-primary ms-2" @click="load">重新載入</button>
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
            <router-link :to="categoryLink(current.slug)" class="menu-link" @click="open = null">
              全部{{ current.name }} <i class="bi bi-chevron-right small"></i>
            </router-link>
          </h2>
          <ul class="list-unstyled d-flex flex-wrap mb-0">
            <li v-for="child in content.children" :key="child.id" class="me-3">
              <router-link :to="categoryLink(child.slug)" class="menu-link" @click="open = null">{{ child.name }}</router-link>
            </li>
          </ul>
        </template>
      </div>
    </transition>
  </nav>
</template>

<script setup>
import { computed, nextTick, onBeforeUnmount, ref, useTemplateRef } from 'vue'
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
async function selectCategory(item, event) {
  if (open.value === item.productTypeId) {
    open.value = null
    router.push(categoryLink(item.slug))
    return
  }
  const button = event.currentTarget
  open.value = item.productTypeId
  await load()
  // 用鍵盤打開的，游標移到選單的第一個連結；detail 是滑鼠按了幾下
  if (event.detail !== 0 || open.value !== item.productTypeId) return
  opener = button
  await nextTick()
  menu.value?.querySelector('a, button')?.focus()
}

const menu = useTemplateRef('menu')
let opener = null
function closeByKey() {
  if (menu.value?.contains(document.activeElement)) opener?.focus()
  open.value = null
}
/** 用 Tab 離開整個選單就收起來。點到空白處時沒有下一個焦點，不算離開 */
function closeWhenLeft({ currentTarget, relatedTarget }) {
  if (relatedTarget && !currentTarget.contains(relatedTarget)) open.value = null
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
  background: linear-gradient(#e2f3f6, #cbe9ee);
  border-bottom: 1px solid #a9d3da;
}
/* 全部排在同一行：字、圖示與間距跟著視窗寬度縮放，不換行 */
.nav-link {
  position: relative;
  display: flex;
  align-items: center;
  gap: clamp(0.25rem, 0.5vw, 0.5rem);
  height: 100%;
  min-height: 54px;
  padding: 0.5rem clamp(0.25rem, 1vw - 0.5rem, 0.9rem);
  color: var(--main-color-dark);
  font-size: clamp(0.9375rem, 0.5rem + 0.6vw, 1.15rem);
  font-weight: 500;
  white-space: nowrap;
  background: none;
  border: 0;
}
/* 滑過與目前所在的項目，下面有一條線 */
.nav-link::after {
  position: absolute;
  right: 0.3rem;
  bottom: 0;
  left: 0.3rem;
  height: 3px;
  content: '';
  background: linear-gradient(90deg, var(--main-color), var(--glow));
  transform: scaleX(0);
  transition: transform 0.25s ease;
}
.nav-link:hover {
  background: rgba(255, 255, 255, 0.55);
}
.nav-link:hover::after,
.nav-link.active::after {
  transform: none;
}
.nav-link.active {
  color: var(--main-color);
  font-weight: 700;
}
.nav-link.highlight:not(.active) {
  color: #c21f30;
  font-weight: 700;
}
.nav-icon {
  width: 28px;
  height: 28px;
  object-fit: contain;
}
.nav-divider {
  width: 1px;
  height: 24px;
  align-self: center;
  margin: 0 clamp(0.25rem, 0.5vw, 0.75rem);
  background-color: var(--hair);
}
/* 再窄就把圖示放到字的上面，才放得下 */
@media (max-width: 1199.98px) {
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
  background: linear-gradient(160deg, #fff 55%, #e9f6f7);
  border: 1px solid var(--hair);
  border-top: 3px solid var(--main-color);
  border-radius: 0 0 var(--radius) var(--radius);
  box-shadow: 0 18px 36px rgba(3, 52, 62, 0.16);
}
.menu-title {
  padding-bottom: 8px;
  margin-bottom: 10px;
  font-size: 1.1rem;
  font-weight: bold;
  color: var(--main-color);
  border-bottom: 1px solid var(--hair);
}
.menu-link {
  display: inline-block;
  padding: 0.3rem 0.5rem;
  color: var(--bs-body-color);
  text-decoration: none;
  border-radius: var(--radius-sm);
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
  color: var(--bs-body-color);
  text-decoration: none;
  background: var(--soft);
  border: 1px solid var(--button-line);
  border-radius: var(--radius-sm);
  transition: all 0.2s ease;
}
.recommended-brand:hover {
  background: var(--button-tint);
  border-color: var(--main-color);
  transform: translateX(4px);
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
