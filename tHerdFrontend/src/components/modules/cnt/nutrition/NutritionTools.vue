<!-- 健康中心首頁的兩個營養工具：查一種食材、比較幾種食材 -->
<template>
  <div class="tools">
    <section class="deep-panel tool">
      <h3 class="title"><i class="bi bi-search-heart"></i>單項食材分析</h3>
      <p class="lead-text">查一種食材每 100 公克的營養成分，看看哪些營養素最多。</p>
      <dl v-if="counts" class="counts">
        <div><dt>種食材</dt><dd class="number">{{ counts.foods.toLocaleString() }}</dd></div>
        <div><dt>項營養素</dt><dd class="number">{{ counts.analytes }}</dd></div>
      </dl>
      <FoodSearchForm />
      <p class="mt-4 mb-2">常查的食材</p>
      <div class="chips">
        <router-link v-for="food in POPULAR_FOODS" :key="food" :to="{ name: 'cnt-nutrition', query: { q: food } }" class="chip">{{ food }}</router-link>
      </div>
    </section>

    <section class="deep-panel tool">
      <h3 class="title"><i class="bi bi-bar-chart-line"></i>多項食材比較</h3>
      <p class="lead-text">一次比較 {{ COMPARE_MIN_FOODS }} 到 {{ COMPARE_MAX_FOODS }} 種食材，用長條圖、雷達圖等圖表看出差異。</p>
      <AmountBars v-if="example" title="範例：每 100 公克的蛋白質" :foods="example.foods" :unit="example.unit" class="mb-4" />
      <div class="d-flex flex-wrap gap-2 mt-auto">
        <router-link :to="{ name: 'cnt-nutrition-compare' }" class="btn btn-lg btn-glow px-4">開始比較</router-link>
        <router-link v-if="example" :to="EXAMPLE.link" class="btn btn-lg btn-outline-primary px-4">看這個範例</router-link>
      </div>
    </section>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { compareFoods, getAnalytes, searchFoods } from '@/api/modules/cnt/nutrition'
import AmountBars from '@/components/modules/cnt/nutrition/AmountBars.vue'
import FoodSearchForm from '@/components/modules/cnt/nutrition/FoodSearchForm.vue'
import { COMPARE_MAX_FOODS, COMPARE_MIN_FOODS } from '@/constants/nutrition'

const POPULAR_FOODS = ['雞蛋', '菠菜', '地瓜', '芭樂', '鮭魚', '豆腐', '燕麥', '花椰菜', '黑芝麻', '奇異果', '牛奶']

/** 編號對應資料庫的食材（毛豆仁、鯖魚、雞蛋、傳統豆腐）與營養素（蛋白質、熱量、鈣、膳食纖維） */
const FOOD_IDS = [1809, 2181, 2316, 3027]
const PROTEIN_ID = 1156
const EXAMPLE = {
  link: { name: 'cnt-nutrition-compare', query: { foods: FOOD_IDS.join(','), nutrients: [PROTEIN_ID, 1177, 1137, 1179].join(',') } },
}

// 數字與範例都是附帶的，讀不到就不顯示
const counts = ref(null)
Promise.all([searchFoods({ pageSize: 1 }), getAnalytes()])
  .then(([foods, analytes]) => (counts.value = { foods: foods.total, analytes: analytes.length }))
  .catch(() => {})

const example = ref(null)
compareFoods(FOOD_IDS, [PROTEIN_ID])
  .then(({ foods, analytes: [protein] }) => {
    const rows = foods.map((food, i) => ({ ...food, value: protein.values[i] })).filter((food) => food.value > 0)
    if (rows.length) example.value = { foods: rows.sort((a, b) => b.value - a.value), unit: protein.unit }
  })
  .catch(() => {})
</script>

<style scoped>
.tools {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 1.5rem;
}
.tool {
  display: flex;
  flex-direction: column;
  padding: 2.25rem;
  border-radius: var(--radius);
  box-shadow: 0 14px 30px rgba(3, 52, 62, 0.18);
}
.title {
  display: flex;
  align-items: center;
  gap: 1rem;
  font-size: clamp(1.6rem, 1.1rem + 1.3vw, 2.1rem);
  font-weight: 700;
  color: #fff;
}
.title i {
  display: grid;
  flex: 0 0 auto;
  place-items: center;
  width: 68px;
  height: 68px;
  font-size: 2rem;
  color: var(--ink);
  background: linear-gradient(135deg, #b8edf3, var(--glow));
  border-radius: var(--radius);
}
.lead-text {
  margin: 0.75rem 0 1.5rem;
  font-size: 1.1rem;
}
.counts {
  display: flex;
  gap: 2.5rem;
  margin-bottom: 1.75rem;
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
  font-size: 3.25rem;
  font-weight: 700;
  line-height: 1;
  color: #fff;
}
.chips {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.6rem;
}
.chip {
  padding: 0.4rem 1.1rem;
  font-weight: 600;
  color: var(--ink);
  text-decoration: none;
  background: var(--button-tint);
  border-radius: 999px;
  transition: background-color 0.2s ease;
}
.chip:hover {
  background: #c9f1f6;
}

@media (max-width: 1199.98px) {
  .tools {
    grid-template-columns: minmax(0, 1fr);
  }
}
@media (max-width: 575.98px) {
  .tool {
    padding: 1.5rem 1.1rem;
  }
}
</style>
