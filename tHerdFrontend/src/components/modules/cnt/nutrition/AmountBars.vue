<!-- 深色底上的含量長條，最長的是數值最大的那一種。點食材可以看它的營養成分 -->
<template>
  <div class="chart">
    <h3 class="h6 text-white mb-3">{{ title }}</h3>
    <ol class="list-unstyled mb-0">
      <li v-for="food in foods" :key="food.sampleId">
        <router-link :to="{ name: 'cnt-nutrition-detail', params: { id: food.sampleId } }" class="row-link">
          <span class="text-truncate">{{ food.name }}</span>
          <span><span class="bar" :style="{ width: `${(food.value / longest) * 100}%` }"></span></span>
          <span class="number amount">{{ formatAmount(food.value, unit) }}</span>
        </router-link>
      </li>
    </ol>
  </div>
</template>

<script setup>
import { computed } from 'vue'
import { formatAmount } from '@/utils/nutrition'

const props = defineProps({
  title: { type: String, required: true },
  /** [{ sampleId, name, value }] */
  foods: { type: Array, required: true },
  unit: { type: String, default: '' },
})
const longest = computed(() => Math.max(...props.foods.map((food) => food.value)))
</script>

<style scoped>
.chart {
  padding: 1.5rem 1rem 1rem;
  background: rgba(1, 40, 48, 0.42);
  border: 1px solid rgba(95, 211, 224, 0.28);
  border-radius: var(--radius);
}
h3 {
  padding: 0 0.75rem;
}
.row-link {
  display: grid;
  grid-template-columns: 8rem 1fr 6.5rem;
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
