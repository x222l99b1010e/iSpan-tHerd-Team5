<!-- 首頁的營養資料庫：可以直接查食材，右邊放一份含量排行。讀不到資料時整區不顯示 -->
<template>
  <section v-if="stats" class="deep-panel">
    <div class="container layout">
      <div>
        <h2 class="fw-bold text-white">營養資料庫</h2>
        <p class="mb-0">查一種食材每 100 克有什麼，也可以把幾種食材放在一起比較。</p>
        <dl class="counts">
          <div><dt>種食材</dt><dd class="number">{{ stats.foods.toLocaleString() }}</dd></div>
          <div><dt>項營養素</dt><dd class="number">{{ stats.analytes }}</dd></div>
        </dl>
        <FoodSearchForm />
      </div>

      <AmountBars :title="`${RANKING.title}，前 ${RANKING.count} 名`" :foods="stats.ranking" :unit="stats.unit" />
    </div>
  </section>
</template>

<script setup>
import { ref } from 'vue'
import { getAnalytes, searchFoods } from '@/api/modules/cnt/nutrition'
import AmountBars from '@/components/modules/cnt/nutrition/AmountBars.vue'
import FoodSearchForm from '@/components/modules/cnt/nutrition/FoodSearchForm.vue'

/** 排行放哪一類食材、哪一種營養素；編號對應資料庫的食材分類與營養素 */
const RANKING = { title: '水果每 100 克的維生素 C', categoryId: 1003, analyteId: 1198, count: 5 }

const stats = ref(null)
Promise.all([
  searchFoods({ pageSize: 1 }),
  searchFoods({ categoryId: RANKING.categoryId, analyteId: RANKING.analyteId, pageSize: RANKING.count }),
  getAnalytes(),
])
  .then(([all, top, analytes]) => {
    if (!top.items.length) return
    stats.value = {
      foods: all.totalCount,
      analytes: analytes.length,
      ranking: top.items.map(({ sampleId, name, nutrientValue }) => ({ sampleId, name, value: nutrientValue })),
      unit: analytes.find((analyte) => analyte.analyteId === RANKING.analyteId)?.unit,
    }
  })
  .catch(() => {})
</script>

<style scoped>
.layout {
  display: grid;
  grid-template-columns: 5fr 7fr;
  gap: 4rem;
  align-items: center;
  padding-top: 4rem;
  padding-bottom: 4rem;
}
.counts {
  display: flex;
  gap: 2.5rem;
  margin: 1.5rem 0;
}
.counts > div {
  display: flex;
  flex-direction: column-reverse;
}
.counts dt {
  font-weight: 400;
}
.counts dd {
  margin: 0;
  font-size: 3rem;
  font-weight: 700;
  line-height: 1;
  color: #fff;
}

@media (max-width: 991.98px) {
  .layout {
    grid-template-columns: minmax(0, 1fr);
    gap: 2rem;
    padding-top: 2.5rem;
    padding-bottom: 2.5rem;
  }
}
</style>
