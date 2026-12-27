<!-- 離門檻還有多少的進度條 -->
<template>
  <div class="progress-track" role="progressbar" :aria-valuenow="percent" aria-valuemin="0" aria-valuemax="100">
    <div class="progress-fill" :class="color" :style="{ width: `${percent}%` }"></div>
    <span class="progress-text">{{ percent }}%</span>
  </div>
</template>

<script setup>
import { computed } from 'vue'

const props = defineProps({
  value: { type: Number, required: true },
  max: { type: Number, required: true },
  color: { type: String, default: 'teal' },
})

// 無條件捨去，還沒到門檻時不會顯示 100%
const percent = computed(() =>
  props.max > 0 ? Math.min(Math.max(Math.floor((props.value / props.max) * 100), 0), 100) : 100,
)
</script>

<style scoped>
.progress-track {
  position: relative;
  height: 22px;
  background: rgba(0, 0, 0, 0.08);
  border-radius: var(--radius);
  overflow: hidden;
}
.progress-fill {
  height: 100%;
  border-radius: var(--radius);
  transition: width 0.6s ease;
}
.teal {
  background: linear-gradient(90deg, var(--main-color), rgb(77, 180, 193));
}
.orange {
  background: linear-gradient(90deg, #ffc107, #ff9800);
}
.progress-text {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 0.75rem;
  font-weight: 700;
  color: var(--bs-body-color);
}
</style>
