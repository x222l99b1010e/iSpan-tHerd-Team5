<!-- 頁面各區塊的標題。要放「查看全部」這類連結時用插槽，會靠右對齊 -->
<template>
  <div class="heading mb-4">
    <h2 class="h3 fw-bold main-color-green-text mb-0">{{ title }}</h2>
    <div v-if="$slots.default" class="action"><slot /></div>
  </div>
</template>

<script setup>
defineProps({ title: { type: String, required: true } })
</script>

<style scoped>
.heading {
  display: grid;
  grid-template-columns: 1fr auto 1fr;
  align-items: center;
}
h2 {
  grid-column: 2;
  text-align: center;
}
h2::after {
  display: block;
  width: 48px;
  height: 3px;
  margin: 0.6rem auto 0;
  content: '';
  background: currentcolor;
  border-radius: 2px;
}
.action {
  justify-self: end;
}
</style>
