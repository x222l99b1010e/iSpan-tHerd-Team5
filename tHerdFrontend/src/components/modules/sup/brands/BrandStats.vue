<template>
  <section class="panel stats">
    <h2 class="h5 fw-bold text-center mb-4"><i class="bi bi-bar-chart-line-fill me-2"></i>品牌概況</h2>
    <dl class="row g-3 mb-0">
      <div v-for="item in items" :key="item.label" class="col-sm-4 item">
        <dt><span class="icon"><i class="bi" :class="item.icon"></i></span>{{ item.label }}</dt>
        <dd>{{ item.value }}</dd>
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
  const { productCount, soldQty, favoriteCount } = props.brand
  return [
    { label: '上架商品', value: `${productCount.toLocaleString()} 項`, icon: 'bi-box-seam' },
    { label: '總銷售量', value: `${soldQty.toLocaleString()} 件`, icon: 'bi-bag-check-fill' },
    { label: '收藏人數', value: `${favoriteCount.toLocaleString()} 人`, icon: 'bi-heart-fill' },
  ]
})
</script>

<style scoped>
.stats {
  padding: 1.5rem;
  color: var(--main-color);
  border-top: 4px solid var(--brand);
}
.item {
  --side: calc(var(--bs-gutter-x) * 0.5);
  position: relative;
  display: flex;
  flex-direction: column;
  justify-content: center;
  min-height: 46px;
  padding-left: calc(var(--side) + 58px);
}
.icon {
  position: absolute;
  top: calc(50% - 23px);
  left: var(--side);
  display: flex;
  align-items: center;
  justify-content: center;
  width: 46px;
  height: 46px;
  font-size: 1.3rem;
  background: var(--pale);
  border-radius: 50%;
}
dt {
  font-size: 0.9rem;
  font-weight: 400;
  color: var(--bs-secondary-color);
}
dd {
  margin: 0;
  font-size: 1.15rem;
  font-weight: 700;
  color: var(--bs-body-color);
  overflow-wrap: anywhere;
}
</style>
