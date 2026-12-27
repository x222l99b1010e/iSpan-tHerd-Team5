<template>
  <button type="button" class="fav-btn" :aria-pressed="on" :aria-label="`收藏 ${brandName}`" :title="on ? '取消收藏' : '收藏品牌'">
    <i class="bi" :class="on ? 'bi-heart-fill' : 'bi-heart'"></i>
  </button>
</template>

<script setup>
defineProps({
  on: { type: Boolean, required: true },
  brandName: { type: String, required: true },
})
</script>

<style scoped>
.fav-btn {
  display: inline-flex;
  flex: 0 0 auto;
  align-items: center;
  justify-content: center;
  width: 32px;
  height: 32px;
  color: #b91c1c;
  background: #fbd5d8;
  border: 1px solid #eda3aa;
  border-radius: 50%;
  transition: all 0.15s ease;
}
.fav-btn:hover {
  background: #f6b8be;
}
.fav-btn[aria-pressed='true'] {
  color: #fff;
  background: #dc2626;
  border-color: #dc2626;
}
</style>
