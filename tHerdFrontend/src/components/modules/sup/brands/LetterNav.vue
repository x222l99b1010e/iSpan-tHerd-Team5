<!-- A–Z 索引，捲動時固定在頁首下方。沒有品牌的字母不能按 -->
<template>
  <nav class="letter-nav" aria-label="依字母找品牌">
    <button
      v-for="letter in LETTERS"
      :key="letter"
      type="button"
      class="letter"
      :class="{ active: letter === active }"
      :disabled="!letters.includes(letter)"
      :aria-current="letter === active ? 'true' : null"
      @click="$emit('jump', letter)"
    >
      {{ letter }}
    </button>
  </nav>
</template>

<script setup>
defineProps({
  letters: { type: Array, required: true },
  active: { type: String, default: '' },
})
defineEmits(['jump'])

const LETTERS = [...'ABCDEFGHIJKLMNOPQRSTUVWXYZ', '0-9']
</script>

<style scoped>
.letter-nav {
  position: sticky;
  top: var(--header-height);
  z-index: 10;
  display: flex;
  flex-wrap: wrap;
  justify-content: center;
  gap: 6px;
  padding: 10px 12px;
  background: #f8fafc;
  border-radius: 10px;
}
.letter {
  min-width: 36px;
  height: 34px;
  padding: 0 8px;
  font-weight: 600;
  color: var(--main-color);
  background: #fff;
  border: 1px solid #dfe5e8;
  border-radius: 999px;
  transition: all 0.2s ease;
}
.letter:hover:not(:disabled),
.letter.active {
  color: #fff;
  background: var(--main-color);
  border-color: var(--main-color);
}
.letter:disabled {
  color: #9aa5ab;
  background: transparent;
  border-color: transparent;
}

/* 手機放不下一整排，改成左右滑動 */
@media (max-width: 767.98px) {
  .letter-nav {
    position: static;
    flex-wrap: nowrap;
    justify-content: flex-start;
    overflow-x: auto;
  }
  .letter {
    flex: 0 0 auto;
  }
}
</style>
