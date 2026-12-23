<!-- 最近瀏覽的商品，可以左右捲動 -->
<template>
  <section v-if="products.length" class="recently-viewed container position-relative">
    <h2 class="h3 fw-bold text-center mb-4">最近瀏覽的商品</h2>

    <button type="button" class="scroll-btn left" aria-label="往左捲動" @click="scroll(-300)"><i class="bi bi-chevron-left"></i></button>
    <button type="button" class="scroll-btn right" aria-label="往右捲動" @click="scroll(300)"><i class="bi bi-chevron-right"></i></button>

    <div ref="track" class="scroll-container d-flex flex-nowrap gap-3 overflow-auto px-2 py-1">
      <div v-for="product in products" :key="product.productId" class="card-slot flex-shrink-0">
        <ProductCard :product="product" compact />
      </div>
    </div>
  </section>
</template>

<script setup>
import { onBeforeUnmount, onMounted, ref } from 'vue'
import ProductCard from '@/components/modules/prod/card/ProductCard.vue'
import { RECENTLY_VIEWED_CHANGED, readRecentlyViewed } from '@/utils/recentlyViewed'

const products = ref([])
const track = ref(null)

const load = () => (products.value = readRecentlyViewed())
const scroll = (left) => track.value.scrollBy({ left, behavior: 'smooth' })

onMounted(() => {
  load()
  window.addEventListener(RECENTLY_VIEWED_CHANGED, load)
})
onBeforeUnmount(() => window.removeEventListener(RECENTLY_VIEWED_CHANGED, load))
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
  width: 36px;
  height: 36px;
  display: flex;
  align-items: center;
  justify-content: center;
  color: white;
  background: #0f5b5c;
  border: none;
  border-radius: 50%;
}
.scroll-btn:hover {
  background: #0b3f40;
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
