<!-- ECharts 圖表：設定改變時重畫，寬度跟著外層調整 -->
<template>
  <div ref="box" role="img" :aria-label="label" :style="{ height }"></div>
</template>

<script setup>
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { createChart } from '@/utils/echarts'

const props = defineProps({
  option: { type: Object, required: true },
  label: { type: String, required: true },
  height: { type: String, default: '420px' },
})

const box = ref(null)
let chart = null
const resizer = new ResizeObserver(() => chart?.resize())

onMounted(() => {
  chart = createChart(box.value)
  chart.setOption(props.option)
  resizer.observe(box.value)
})
watch(
  () => props.option,
  (option) => chart?.setOption(option, true),
)
onBeforeUnmount(() => {
  resizer.disconnect()
  chart?.dispose()
})
</script>
