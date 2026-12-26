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
  background: rgba(255, 255, 255, 0.92);
  border: 1px solid var(--hair);
  border-radius: var(--radius);
}
.letter {
  min-width: 36px;
  height: 34px;
  padding: 0 8px;
  font-weight: 600;
  color: var(--ink);
  background: var(--soft);
  border: 1px solid var(--button-line);
  border-radius: var(--radius-sm);
  transition: all 0.2s ease;
}
.letter:hover:not(:disabled),
.letter.active {
  color: #fff;
  background: var(--main-color);
  border-color: var(--main-color);
}
.letter:disabled {
  color: #8b999d;
  background: #dfe7e9;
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
