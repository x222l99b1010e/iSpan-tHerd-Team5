<!-- 商品篩選：桌機固定在左邊，手機從側邊滑出。按「套用」才會重新查詢 -->
<template>
  <aside :id="PANEL_ID" ref="element" class="filter-panel offcanvas-lg offcanvas-start" tabindex="-1" :aria-labelledby="`${PANEL_ID}-title`">
    <div class="offcanvas-header border-bottom">
      <span class="fw-bold fs-5">篩選條件</span>
      <button type="button" class="btn-close" data-bs-dismiss="offcanvas" :data-bs-target="`#${PANEL_ID}`" aria-label="關閉"></button>
    </div>

    <form class="panel-body" @submit.prevent="apply">
      <div class="panel-scroll">
        <h2 :id="`${PANEL_ID}-title`" class="h5 fw-bold mb-3 d-none d-lg-block">篩選條件</h2>
        <BrandFilter v-model="draft.brandIds" />
        <PriceFilter v-model:min="draft.minPrice" v-model:max="draft.maxPrice" :error="priceError" />
        <RatingFilter v-model="draft.rating" />
        <AttributeFilter v-model="draft.attributes" />
      </div>
      <div class="d-flex justify-content-between p-2 border-top bg-white">
        <button type="button" class="btn btn-outline-secondary btn-sm" @click="clear">清除篩選</button>
        <button class="btn btn-primary btn-sm" :disabled="!!priceError">套用</button>
      </div>
    </form>
  </aside>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import BrandFilter from './BrandFilter.vue'
import PriceFilter from './PriceFilter.vue'
import RatingFilter from './RatingFilter.vue'
import AttributeFilter from './AttributeFilter.vue'
import { useOffcanvas } from '@/composables/useModal'
import { emptyFilters } from '@/utils/productFilters'

const PANEL_ID = 'product-filter'

const route = useRoute()
const props = defineProps({ filters: { type: Object, required: true } })
const emit = defineEmits(['apply'])

const draft = ref(emptyFilters())
// 換頁、換排序時網址也會變，條件真的不同才蓋掉勾到一半的內容
watch(
  () => JSON.stringify(props.filters),
  (filters) => (draft.value = JSON.parse(filters)),
  { immediate: true },
)

const priceError = computed(() => {
  const { minPrice, maxPrice } = draft.value
  if (minPrice < 0 || maxPrice < 0) return '價格不能小於 0'
  return minPrice !== null && maxPrice !== null && minPrice > maxPrice ? '最低價不能高於最高價' : ''
})

const { element, hide: close } = useOffcanvas()
function apply() {
  emit('apply', draft.value)
  close()
}
function clear() {
  draft.value = emptyFilters()
  apply()
}

// 手機版開著的時候換頁也要關掉，不然整頁會鎖住不能捲動
watch(() => route.fullPath, close)
</script>

<style scoped>
.filter-panel {
  --bs-offcanvas-width: 300px;
  --bs-offcanvas-zindex: 1060;
}
.panel-body {
  display: flex;
  flex-direction: column;
  flex: 1;
  min-height: 0;
}
.panel-scroll {
  flex: 1;
  overflow-y: auto;
  padding: 1rem;
}
@media (min-width: 992px) {
  .filter-panel {
    position: sticky;
    top: calc(var(--header-height) + 24px);
    max-height: calc(100vh - 276px); /* 頁面在最上面時，下方的「套用」也要看得到 */
    display: flex;
    overflow: hidden;
    background-image: linear-gradient(#fff, #fff); /* Bootstrap 在桌機強制把底色設成透明 */
    border: 1px solid var(--hair);
    border-radius: var(--radius);
    box-shadow: var(--shadow-soft);
  }
}
</style>
