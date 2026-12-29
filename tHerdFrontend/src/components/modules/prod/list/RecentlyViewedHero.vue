<!-- 最近瀏覽的商品，可以左右捲動 -->
<template>
  <section v-if="products.length" class="recently-viewed container position-relative">
    <SectionHeading title="最近瀏覽的商品" />

    <template v-if="scrollable">
      <button type="button" class="arrow-button scroll-btn left" aria-label="往左捲動" @click="scroll(-300)"><i class="bi bi-chevron-left"></i></button>
      <button type="button" class="arrow-button scroll-btn right" aria-label="往右捲動" @click="scroll(300)"><i class="bi bi-chevron-right"></i></button>
    </template>

    <div ref="track" class="scroll-container d-flex flex-nowrap gap-3 overflow-auto px-2 py-1">
      <div v-for="product in products" :key="product.productId" class="card-slot flex-shrink-0">
        <ProductCard :product="product" compact />
      </div>
    </div>
  </section>
</template>

<script setup>
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { searchProducts } from '@/api/modules/prod/products'
import ProductCard from '@/components/modules/prod/card/ProductCard.vue'
import SectionHeading from '@/components/ui/SectionHeading.vue'
import { RECENTLY_VIEWED_CHANGED, readRecentlyViewed } from '@/utils/recentlyViewed'

const props = defineProps({
  /** 不要列出的商品，放在商品頁時是正在看的這一個 */
  exclude: { type: Number, default: null },
})

const products = ref([])
const track = ref(null)
/** 商品放得下時不用顯示左右按鈕 */
const scrollable = ref(false)

let latest = 0
async function load() {
  const current = ++latest
  const ids = readRecentlyViewed().filter((id) => id !== props.exclude)
  try {
    const { items } = ids.length ? await searchProducts({ productIds: ids, pageSize: ids.length }) : { items: [] }
    // 已經下架的查不到，就不列出來
    if (current === latest) products.value = ids.map((id) => items.find((item) => item.productId === id)).filter(Boolean)
  } catch {
    // 附帶的區塊，讀不到就保留原本的
  }
}
watch(() => props.exclude, load)

const measure = () => (scrollable.value = track.value?.scrollWidth > track.value?.clientWidth + 1)
watch(products, measure, { flush: 'post' })
const scroll = (left) => track.value.scrollBy({ left, behavior: 'smooth' })

onMounted(() => {
  load()
  window.addEventListener(RECENTLY_VIEWED_CHANGED, load)
  window.addEventListener('resize', measure)
})
onBeforeUnmount(() => {
  window.removeEventListener(RECENTLY_VIEWED_CHANGED, load)
  window.removeEventListener('resize', measure)
})
</script>

<style scoped>
.recently-viewed {
  padding-bottom: 2rem;
}
.card-slot {
  width: 220px;
}
.scroll-container {
  scrollbar-width: none;
}
.scroll-container::-webkit-scrollbar {
  display: none;
}
.scroll-btn {
  position: absolute;
  top: 50%;
  transform: translateY(-50%);
  z-index: 10;
}
.scroll-btn.left {
  left: -10px;
}
.scroll-btn.right {
  right: -10px;
}
@media (max-width: 1240px) {
  .scroll-btn.left {
    left: 0;
  }
  .scroll-btn.right {
    right: 0;
  }
}
</style>
