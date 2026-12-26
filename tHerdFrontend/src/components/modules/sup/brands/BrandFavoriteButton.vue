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
  color: #dc2626;
  background: #fff;
  border: 1px solid var(--hair);
  border-radius: 50%;
  transition: all 0.15s ease;
}
.fav-btn:hover {
  background: #fff1f2;
  border-color: #fecaca;
}
.fav-btn[aria-pressed='true'] {
  background: #fee2e2;
  border-color: #fca5a5;
}
</style>
