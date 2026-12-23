<!-- 付款、配送、訂單與退換貨申請的狀態標籤，代碼和後台同一份 -->
<template>
  <span class="badge px-3 py-2" :class="view.color">{{ view.text }}</span>
</template>

<script setup>
import { computed } from 'vue'

const VIEWS = {
  payment: {
    pending: ['待付款', 'tag-amber'],
    auth: ['已授權', 'text-bg-info'],
    paid: ['已付款', 'bg-success'],
    failed: ['付款失敗', 'bg-danger'],
    refunding: ['退款中', 'tag-teal'],
    refunded: ['已退款', 'text-bg-info'],
  },
  shipping: {
    unshipped: ['未出貨', 'bg-secondary'],
    pending: ['待出貨', 'bg-secondary'],
    picking: ['揀貨中', 'text-bg-info'],
    packed: ['已打包', 'text-bg-info'],
    shipped: ['已出貨', 'tag-teal'],
    shipping: ['配送中', 'tag-teal'],
    delivered: ['已送達', 'bg-success'],
    returned: ['已退回', 'bg-secondary'],
  },
  order: {
    pending: ['待處理', 'tag-amber'],
    confirmed: ['已確認', 'tag-teal'],
    processing: ['處理中', 'text-bg-info'],
    completed: ['已完成', 'bg-success'],
    rmaing: ['退換貨處理中', 'tag-cyan'],
    cancelled: ['已取消', 'bg-danger'],
  },
  return: {
    pending: ['待審核', 'tag-amber'],
    review: ['審核中', 'text-bg-info'],
    refunding: ['退款中', 'tag-teal'],
    reshipping: ['補寄中', 'tag-cyan'],
    done: ['已完成', 'bg-success'],
    rejected: ['未通過', 'bg-danger'],
  },
}

const props = defineProps({
  kind: { type: String, required: true },
  code: { type: String, required: true },
})

const view = computed(() => {
  const [text, color] = VIEWS[props.kind][props.code] ?? [props.code, 'bg-secondary']
  return { text, color }
})
</script>

<style scoped>
.tag-amber {
  background-color: rgb(255, 193, 7);
  color: #000;
}
.tag-teal {
  background-color: var(--main-color);
}
.tag-cyan {
  background-color: rgb(0, 125, 146);
}
</style>
