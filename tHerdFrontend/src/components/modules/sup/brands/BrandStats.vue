<template>
  <section class="stats shadow-sm">
    <h2 class="h5 fw-bold text-center mb-4"><i class="bi bi-bar-chart-line-fill me-2"></i>品牌概況</h2>
    <dl class="row g-3 mb-0">
      <div v-for="item in items" :key="item.label" class="col-sm-6 col-lg-3 item">
        <span class="icon"><i class="bi" :class="item.icon"></i></span>
        <div>
          <dt>{{ item.label }}</dt>
          <dd>{{ item.value }}</dd>
        </div>
      </div>
    </dl>
  </section>
</template>

<script setup>
import { computed } from 'vue'

const props = defineProps({
  brand: { type: Object, required: true },
})

const items = computed(() => {
  const { productCount, soldQty, favoriteCount, supplierName } = props.brand
  return [
    { label: '上架商品', value: `${productCount.toLocaleString()} 項`, icon: 'bi-box-seam' },
    { label: '總銷售量', value: `${soldQty.toLocaleString()} 件`, icon: 'bi-bag-check-fill' },
    { label: '收藏人數', value: `${favoriteCount.toLocaleString()} 人`, icon: 'bi-heart-fill' },
    { label: '供應商', value: supplierName, icon: 'bi-building' },
  ].filter((item) => item.value)
})
</script>

<style scoped>
.stats {
  padding: 1.5rem;
  color: var(--main-color);
  background: #fff;
  border: 1px solid #e9ecef;
  border-top: 4px solid var(--brand);
  border-radius: 12px;
}
.item {
  display: flex;
  align-items: center;
  gap: 12px;
}
.icon {
  display: flex;
  flex: 0 0 auto;
  align-items: center;
  justify-content: center;
  width: 46px;
  height: 46px;
  font-size: 1.3rem;
  background: #f2f9fa;
  border-radius: 50%;
}
dt {
  font-size: 0.9rem;
  font-weight: 400;
  color: #6c757d;
}
dd {
  margin: 0;
  font-size: 1.15rem;
  font-weight: 700;
  color: #2c3e50;
  overflow-wrap: anywhere;
}
</style>
