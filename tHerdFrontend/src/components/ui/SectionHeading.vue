<!-- 頁面各區塊的標題，右邊是一條刻度線。給 moreTo 時最右邊多一顆「查看全部」 -->
<template>
  <div class="heading mb-4">
    <h2 class="h3 page-title mb-0">{{ title }}</h2>
    <div class="ruler flex-fill" aria-hidden="true"></div>
    <router-link v-if="moreTo" :to="moreTo" class="btn btn-outline-primary more">查看全部<i class="bi bi-chevron-right" aria-hidden="true"></i></router-link>
  </div>
</template>

<script setup>
defineProps({
  title: { type: String, required: true },
  /** 「查看全部」要去的路由 */
  moreTo: { type: Object, default: null },
})
</script>

<style scoped>
.heading {
  display: flex;
  gap: 1.25rem;
  align-items: flex-end;
}
.ruler {
  margin-bottom: 0.35rem;
  color: #8fb8bf;
  mask-image: linear-gradient(90deg, #000, transparent 62%);
}

/* 外形、邊框、陰影和滑過去的效果用全站的次要按鈕，這裡加上箭頭；直接放在淺色的頁面底上，所以底色深一級 */
.more {
  display: inline-flex;
  flex: 0 0 auto;
  gap: 0.6rem;
  align-items: center;
  padding-right: 0.5rem;
}
.more:not(:active) {
  --metal: linear-gradient(135deg, var(--button-tint) 0%, #84ccd7 25%, #6bbecb 50%, var(--button-tint) 75%, #84ccd7 100%);
}
.more i {
  display: grid;
  place-items: center;
  width: 1.5rem;
  height: 1.5rem;
  font-size: 0.75rem;
  color: #fff;
  background: linear-gradient(135deg, rgb(0, 124, 143), var(--main-color-dark));
  border-radius: 4px;
  transition: transform 0.2s ease;
}
.more:hover i {
  transform: translateX(2px);
}
@media (prefers-reduced-motion: reduce) {
  .more i {
    transition: none;
  }
}
</style>
