<!-- 首頁最上面的公告，一則跑完換下一則。沒有公告時不顯示 -->
<template>
  <div v-if="current" class="marquee">
    <component :is="parseLink(current.link) ? 'button' : 'div'" :key="index" type="button" class="content" @animationend="next" @click="openLink(current.link)">
      <strong>{{ current.title }}</strong>
      <span class="ms-3">{{ current.description }}</span>
    </component>
  </div>
</template>

<script setup>
import { computed, onBeforeUnmount, ref } from 'vue'
import { getAds } from '@/api/modules/mkt/ads'
import { useOpenLink } from '@/composables/useOpenLink'
import { parseLink } from '@/utils/safeLink'

const openLink = useOpenLink()
const ads = ref([])
const index = ref(0)
const current = computed(() => ads.value[index.value % ads.value.length])
const next = () => index.value++

/** 系統設定「減少動態效果」時沒有動畫，換下一則改用計時 */
const STILL_MS = 8000
const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)')
const timer = setInterval(() => reducedMotion.matches && ads.value.length > 1 && next(), STILL_MS)
onBeforeUnmount(() => clearInterval(timer))

// 公告只是附帶的資訊，讀不到就不顯示
getAds('Marquee').then((list) => (ads.value = list), () => {})
</script>

<style scoped>
.marquee {
  padding: 0.4rem 0;
  overflow: hidden;
  font-size: 0.9rem;
  color: #c8eef3;
  white-space: nowrap;
  background: var(--ink);
  border-bottom: 1px solid rgba(95, 211, 224, 0.22);
}
.content {
  display: inline-block;
  padding: 0;
  padding-left: 100vw;
  color: inherit;
  background: none;
  border: none;
  animation: marquee 12s linear;
}
.content:hover,
.content:focus-visible {
  animation-play-state: paused;
}
@keyframes marquee {
  to {
    transform: translateX(-100%);
  }
}

/* 系統設定「減少動態效果」時不捲動 */
@media (prefers-reduced-motion: reduce) {
  .content {
    display: block;
    width: 100%;
    padding: 0 1rem;
    white-space: normal;
    text-align: center;
    animation: none;
  }
}
</style>
