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
  width: 48px;
  height: 48px;
  color: #fff;
  font-size: 1.5rem;
  line-height: 1;
  background: var(--main-color-dark);
  border: 1px solid var(--glow);
  border-radius: var(--radius);
  box-shadow: 0 6px 18px rgba(3, 52, 62, 0.28);
  transition: background-color 0.2s ease;
}
.scroll-to-top:hover {
  background: var(--main-color);
}
@media (max-width: 767.98px) {
  .scroll-to-top {
    right: 15px;
    bottom: 15px;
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
