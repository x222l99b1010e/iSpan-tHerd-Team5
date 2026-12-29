<!-- 品牌 A–Z：精選品牌輪播、字母索引與所有品牌 -->
<template>
  <div class="container">
    <h1 class="h2 text-center page-title mb-4">品牌 A–Z</h1>

    <section v-if="featured.length" class="mb-4">
      <SectionHeading title="精選品牌" />
      <BrandCarousel :brands="featured" />
    </section>

    <div v-if="failText" class="text-center py-5">
      <p class="text-danger mb-3">{{ failText }}</p>
      <button type="button" class="btn btn-primary" @click="load">重新載入</button>
    </div>
    <p v-else-if="loading" class="text-center text-muted fs-5 py-5">載入中…</p>
    <template v-else>
      <LetterNav class="mb-4" :letters="shown.map((group) => group.letter)" :active="active" @jump="jump" />
      <BrandGroups v-model:only-favorites="onlyFavorites" :groups="shown" :favorite-ids="ids" :favorite-state="state" @toggle="toggle" @reload="loadFavorites" />
    </template>
  </div>
</template>

<script setup>
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { errorText } from '@/api/http'
import { getBrandGroups, getFeaturedBrands } from '@/api/modules/sup/brands'
import BrandCarousel from '@/components/modules/sup/brands/BrandCarousel.vue'
import BrandGroups from '@/components/modules/sup/brands/BrandGroups.vue'
import LetterNav from '@/components/modules/sup/brands/LetterNav.vue'
import SectionHeading from '@/components/ui/SectionHeading.vue'
import { useFavoriteBrands } from '@/composables/modules/sup/useFavoriteBrands'
import { letterId } from '@/utils/supSlugify'

const featured = ref([])
const groups = ref([])
const { ids, state, load: loadFavorites, toggle } = useFavoriteBrands()
const onlyFavorites = ref(false)
/** 畫面上列出的品牌，字母列也用這一份 */
const shown = computed(() =>
  onlyFavorites.value
    ? groups.value.map((group) => ({ ...group, brands: group.brands.filter((brand) => ids.value.has(brand.brandId)) })).filter((group) => group.brands.length)
    : groups.value,
)
const loading = ref(false)
const failText = ref('')

async function load() {
  loading.value = true
  failText.value = ''
  try {
    groups.value = await getBrandGroups()
  } catch (err) {
    failText.value = errorText(err, '讀不到品牌，請稍後再試')
  } finally {
    loading.value = false
  }
}
load()
// 讀不到精選品牌時整區不顯示，不影響下面的清單
getFeaturedBrands().then((brands) => (featured.value = brands), () => {})

const jump = (letter) => document.getElementById(letterId(letter))?.scrollIntoView({ behavior: 'smooth' })

/** 目前捲到哪個字母：標題已經到達跳過去時會停住的位置 */
const active = ref('')
function markActive() {
  const pageOffset = parseFloat(getComputedStyle(document.documentElement).scrollPaddingTop)
  const passed = shown.value.filter(({ letter }) => {
    const section = document.getElementById(letterId(letter))
    return section && section.getBoundingClientRect().top <= pageOffset + parseFloat(getComputedStyle(section).scrollMarginTop) + 1
  })
  active.value = passed.at(-1)?.letter ?? ''
}
onMounted(() => window.addEventListener('scroll', markActive, { passive: true }))
onBeforeUnmount(() => window.removeEventListener('scroll', markActive))
</script>
