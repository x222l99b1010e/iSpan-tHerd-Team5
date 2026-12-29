<!-- 離門檻還有多少的進度條。數字放在外面，進度條填到哪裡都看得清楚 -->
<template>
  <div class="d-flex align-items-center gap-2">
    <div class="progress-track" role="progressbar" :aria-label="label" :aria-valuenow="percent" aria-valuemin="0" aria-valuemax="100">
      <div class="progress-fill" :class="color" :style="{ width: `${percent}%` }"></div>
    </div>
    <span class="progress-text number" aria-hidden="true">{{ percent }}%</span>
  </div>
</template>

<script setup>
import { computed } from 'vue'

const props = defineProps({
  value: { type: Number, required: true },
  max: { type: Number, required: true },
  color: { type: String, default: 'teal' },
  /** 報讀軟體念的名稱，例如「離免運的進度」 */
  label: { type: String, required: true },
})

// 無條件捨去，還沒到門檻時不會顯示 100%
const percent = computed(() =>
  props.max > 0 ? Math.min(Math.max(Math.floor((props.value / props.max) * 100), 0), 100) : 100,
)
</script>

<style scoped>
.progress-track {
  flex: 1;
  height: 16px;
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
  background: linear-gradient(90deg, var(--main-color), rgb(var(--cyan-rgb)));
}
.orange {
  background: linear-gradient(90deg, #ffc107, #ff9800);
}
.progress-text {
  min-width: 2.6rem;
  font-size: 0.95rem;
  font-weight: 700;
  text-align: right;
  color: var(--bs-body-color);
}
</style>
