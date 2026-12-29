<template>
  <button type="button" class="card" :class="{ flipped: isOpen }" :aria-label="`第 ${number} 張，${isOpen ? name : '蓋著'}`" @click="isOpen || $emit('flip')">
    <span class="inner">
      <span class="front"><img src="/images/Game/back.webp" alt="" /></span>
      <span class="back"><img v-if="image" :src="image" alt="" /></span>
    </span>
  </button>
</template>

<script setup>
import { computed } from 'vue'

const props = defineProps({
  /** 第幾張 */
  number: { type: Number, required: true },
  image: { type: String, default: null },
  /** 圖案的名稱 */
  name: { type: String, default: '' },
  isFlipped: { type: Boolean, default: false },
  isMatched: { type: Boolean, default: false },
})
defineEmits(['flip'])

const isOpen = computed(() => props.isFlipped || props.isMatched)
</script>

<style scoped>
.card {
  padding: 0;
  border: 0;
  background: none;
  width: 100%;
  aspect-ratio: 1 / 1.4;
  box-shadow: none;
  perspective: 1000px;
  cursor: pointer;
  transition: transform 0.2s ease;
}
.card:hover {
  transform: scale(1.04);
}
.inner {
  display: block;
  width: 100%;
  height: 100%;
  position: relative;
  transform-style: preserve-3d;
  transition: transform 0.6s;
}
.card.flipped .inner {
  transform: rotateY(180deg);
}
.front,
.back {
  position: absolute;
  inset: 0;
  border-radius: var(--radius);
  backface-visibility: hidden;
  overflow: hidden;
  border: 2px solid var(--main-color);
  display: flex;
  align-items: center;
  justify-content: center;
  box-sizing: border-box;
}
.front {
  background: var(--cell-gradient);
}
.front img {
  width: 70%;
  height: auto;
  object-fit: contain;
}
.back {
  transform: rotateY(180deg);
  background: #ffffff;
}
.back img {
  width: 70%;
  height: auto;
  object-fit: contain;
}
</style>
