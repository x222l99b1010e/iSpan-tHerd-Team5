<template>
  <transition name="fade">
    <button v-show="isVisible" type="button" class="scroll-to-top" aria-label="回到頁面最上方" @click="scrollToTop">
      <i class="bi bi-chevron-bar-up"></i>
    </button>
  </transition>
</template>

<script setup>
import { onMounted, onUnmounted, ref } from 'vue'

const isVisible = ref(false)
const update = () => (isVisible.value = window.scrollY > 300)
const scrollToTop = () => window.scrollTo({ top: 0, behavior: 'smooth' })

onMounted(() => window.addEventListener('scroll', update, { passive: true }))
onUnmounted(() => window.removeEventListener('scroll', update))
</script>

<style scoped>
.scroll-to-top {
  position: fixed;
  right: 30px;
  bottom: 30px;
  z-index: 1030;
  width: 80px;
  height: 80px;
  color: white;
  font-size: 2.5rem;
  line-height: 1;
  background-color: var(--main-color);
  border: none;
  border-radius: 50%;
  box-shadow: 0 2px 8px rgba(0, 0, 0, 0.3);
  transition: background-color 0.3s;
}
.scroll-to-top:hover {
  background-color: rgb(0, 135, 150);
}
@media (max-width: 768px) {
  .scroll-to-top {
    right: 15px;
    bottom: 15px;
    width: 48px;
    height: 48px;
    font-size: 1.5rem;
  }
}
.fade-enter-active,
.fade-leave-active {
  transition: opacity 0.4s;
}
.fade-enter-from,
.fade-leave-to {
  opacity: 0;
}
</style>
