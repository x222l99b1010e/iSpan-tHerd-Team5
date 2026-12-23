<!-- 商品卡片右上角的標籤，文字是後台設定的商品標籤名稱 -->
<template>
  <div class="product-badge" :class="COLORS[badge] || 'gray'">{{ badge }}</div>
</template>

<script setup>
defineProps({ badge: { type: String, required: true } })

const COLORS = {
  '特價!': 'red',
  '只限 tHerd': 'green',
  新品搶先購: 'blue',
  '好物試用!': 'coral',
}
</script>

<style scoped>
.product-badge {
  position: absolute;
  z-index: 1;
  top: 10px;
  right: 10px;
  padding: 0.25rem 0.5rem;
  border-radius: 0.5rem;
  font-size: 0.75rem;
  font-weight: bold;
  color: white;
}
.red {
  background-color: #dc3545;
}
.green {
  background-color: #1f7a34;
}
.blue {
  background-color: #2f6bc4;
}
.coral {
  background-color: #c4472a;
}
.gray {
  background-color: #6c757d;
}
</style>
