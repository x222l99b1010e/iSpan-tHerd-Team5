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
        <form class="d-flex gap-2" role="search" @submit.prevent="search">
          <input v-model="keyword" type="search" class="form-control" placeholder="例如：芭樂、鮭魚、豆腐" aria-label="食材名稱" maxlength="100" />
          <button class="btn px-4 text-nowrap submit">查詢</button>
        </form>
      </div>

      <div class="chart">
        <h3 class="h6 text-white mb-3">{{ RANKING.title }}，前 {{ RANKING.count }} 名</h3>
        <ol class="list-unstyled mb-0">
          <li v-for="food in stats.ranking" :key="food.sampleId">
            <router-link :to="{ name: 'cnt-nutrition-detail', params: { id: food.sampleId } }" class="row-link">
              <span class="text-truncate">{{ food.name }}</span>
              <span class="track"><span class="bar" :style="{ width: `${(food.nutrientValue / stats.ranking[0].nutrientValue) * 100}%` }"></span></span>
              <span class="number amount">{{ formatAmount(food.nutrientValue, stats.unit) }}</span>
            </router-link>
          </li>
        </ol>
      </div>
    </div>
  </section>
</template>

<script setup>
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { getAnalytes, searchFoods } from '@/api/modules/cnt/nutrition'
import { formatAmount } from '@/utils/nutrition'

/** 排行放哪一類食材、哪一種營養素；編號對應資料庫的食材分類與營養素 */
const RANKING = { title: '水果每 100 克的維生素 C', categoryId: 1003, analyteId: 1198, count: 5 }

const stats = ref(null)
Promise.all([
  searchFoods({ pageSize: 1 }),
  searchFoods({ categoryId: RANKING.categoryId, analyteId: RANKING.analyteId, pageSize: RANKING.count }),
  getAnalytes(),
]).then(
  ([all, top, analytes]) => {
    if (!top.items.length) return
    stats.value = {
      foods: all.totalCount,
      analytes: analytes.length,
      ranking: top.items,
      unit: analytes.find((analyte) => analyte.analyteId === RANKING.analyteId)?.unit,
    }
  },
  () => {},
)

const router = useRouter()
const keyword = ref('')
const search = () => router.push({ name: 'cnt-nutrition', query: { q: keyword.value.trim() || undefined } })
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
.form-control {
  height: 46px;
  color: #fff;
  background: rgba(1, 40, 48, 0.45);
  border-color: #5fa7b1;
}
.form-control::placeholder {
  color: #a5cdd3;
}
.submit,
.submit:hover {
  font-weight: 700;
  color: var(--ink);
  background: var(--glow);
}

.chart {
  padding: 1.5rem 1rem 1rem;
  background: rgba(1, 40, 48, 0.42);
  border: 1px solid rgba(95, 211, 224, 0.28);
  border-radius: var(--radius);
}
.chart h3 {
  padding: 0 0.75rem;
}
.row-link {
  display: grid;
  grid-template-columns: 9rem 1fr 6.5rem;
  gap: 1rem;
  align-items: center;
  padding: 0.45rem 0.75rem;
  color: inherit;
  text-decoration: none;
  border-radius: var(--radius-sm);
}
.row-link:hover {
  color: #fff;
  background: rgba(95, 211, 224, 0.14);
}
.bar {
  display: block;
  height: 12px;
  background: linear-gradient(90deg, #0d8ea3, var(--glow));
  border-radius: 0 4px 4px 0;
}
.amount {
  font-size: 1.1rem;
  font-weight: 700;
  color: #fff;
  text-align: right;
}

@media (max-width: 991.98px) {
  .layout {
    grid-template-columns: minmax(0, 1fr);
    gap: 2rem;
    padding-top: 2.5rem;
    padding-bottom: 2.5rem;
  }
}
@media (max-width: 575.98px) {
  .chart {
    padding: 1.1rem 0.25rem 0.5rem;
  }
  .row-link {
    grid-template-columns: 6.5rem 1fr 5.5rem;
    gap: 0.6rem;
  }
}
</style>
