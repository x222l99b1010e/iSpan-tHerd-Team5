<template>
  <div class="game-page">
    <MemoryGame />
  </div>
</template>

<script setup>
import MemoryGame from '@/components/modules/mkt/Game/MemoryGame.vue'

defineOptions({ name: 'GamePage' })
</script>

<style scoped>
.game-page {
  min-height: 100vh;
  padding-top: 40px;
  background: #f9fafb;
}
</style>
