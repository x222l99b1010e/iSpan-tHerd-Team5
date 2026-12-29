<!-- 品牌輪播。ranked 時前三名標獎盃，其他標名次 -->
<template>
  <div class="brand-carousel" @mouseenter="stop" @mouseleave="play" @focusin="stop" @focusout="play">
    <button type="button" class="arrow-button" aria-label="往前" @click="step(-1)"><i class="bi bi-chevron-left"></i></button>
    <ul ref="track" class="track list-unstyled mb-0">
      <li v-for="(brand, index) in brands" :key="brand.brandId" class="item">
        <router-link :to="toBrandSlug(brand.brandName, brand.brandId)" class="panel panel-link brand-link">
          <span v-if="ranked" class="rank number" :class="RANKS[index]?.color">
            <i v-if="RANKS[index]" class="bi" :class="RANKS[index].icon"></i>
            <template v-else><span aria-hidden="true">{{ index + 1 }}</span></template>
            <span class="visually-hidden">第 {{ index + 1 }} 名</span>
          </span>
          <img :src="brand.logoUrl || FALLBACK_LOGO" alt="" loading="lazy" @error="useFallback" />
          <span class="brand-name">{{ brand.brandName }}</span>
        </router-link>
      </li>
    </ul>
    <button type="button" class="arrow-button" aria-label="往後" @click="step(1)"><i class="bi bi-chevron-right"></i></button>
    <button v-if="canPlay" type="button" class="arrow-button pause" :aria-label="paused ? '繼續輪播' : '暫停輪播'" :title="paused ? '繼續輪播' : '暫停輪播'" @click="paused = !paused">
      <i class="bi" :class="paused ? 'bi-play-fill' : 'bi-pause-fill'"></i>
    </button>
  </div>
</template>

<script setup>
import { onBeforeUnmount, onMounted, ref, useTemplateRef } from 'vue'
import { toBrandSlug } from '@/utils/supSlugify'

defineProps({
  brands: { type: Array, required: true },
  ranked: { type: Boolean, default: false },
})

const FALLBACK_LOGO = '/homePageIcon/tHerd-header.png'
const INTERVAL = 3000
const RANKS = [
  { icon: 'bi-trophy-fill', color: 'gold' },
  { icon: 'bi-trophy-fill', color: 'silver' },
  { icon: 'bi-trophy-fill', color: 'bronze' },
]

function useFallback({ target }) {
  if (!target.src.endsWith(FALLBACK_LOGO)) target.src = FALLBACK_LOGO
}

const track = useTemplateRef('track')

/** 移動一格；到底之後回到另一頭 */
function step(direction) {
  const { scrollLeft, scrollWidth, clientWidth, firstElementChild } = track.value
  if (!firstElementChild) return
  const last = scrollWidth - clientWidth
  const atEnd = direction > 0 ? scrollLeft >= last - 1 : scrollLeft <= 1
  const left = atEnd ? (direction > 0 ? 0 : last) : scrollLeft + direction * firstElementChild.offsetWidth
  track.value.scrollTo({ left, behavior: 'smooth' })
}

// 系統設定「減少動態效果」的人不自動輪播
const canPlay = !window.matchMedia('(prefers-reduced-motion: reduce)').matches
/** 使用者按了暫停，滑鼠移開之後也不自動開始 */
const paused = ref(false)
let timer
function stop() {
  clearInterval(timer)
}
function play() {
  stop()
  if (canPlay && !paused.value) timer = setInterval(() => step(1), INTERVAL)
}
onMounted(play)
onBeforeUnmount(stop)
</script>

<style scoped>
.brand-carousel {
  position: relative;
  display: flex;
  align-items: center;
  gap: 0.5rem;
}
.track {
  display: flex;
  flex: 1 1 auto;
  padding: 10px 0;
  overflow-x: auto;
  scroll-snap-type: x mandatory;
  scrollbar-width: none;
}
.track::-webkit-scrollbar {
  display: none;
}
.item {
  flex: 0 0 50%;
  padding: 0 8px;
  scroll-snap-align: start;
}
.brand-link {
  position: relative;
  display: block;
  height: 100%;
  padding: 12px;
  color: var(--title-color);
  text-align: center;
}
.brand-link img {
  width: 100%;
  height: 80px;
  object-fit: contain;
}
.brand-name {
  display: block;
  margin-top: 8px;
  overflow: hidden;
  font-size: 0.95rem;
  font-weight: 600;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.rank {
  position: absolute;
  top: 6px;
  left: 12px;
  font-size: 1.15rem;
  font-weight: 700;
  color: var(--main-color);
}
.rank.gold,
.rank.silver,
.rank.bronze {
  font-size: 1.3rem;
}
.rank.gold {
  color: #eab308;
}
.rank.silver {
  color: #9ca3af;
}
.rank.bronze {
  color: #b45309;
}

.pause {
  position: absolute;
  right: 6px;
  bottom: 6px;
  width: 28px;
  height: 28px;
  padding: 0;
  line-height: 1;
}

@media (max-width: 575.98px) {
  .arrow-button:not(.pause) {
    display: none;
  }
}
@media (min-width: 576px) {
  .item {
    flex-basis: 33.3333%;
  }
}
@media (min-width: 768px) {
  .item {
    flex-basis: 25%;
  }
}
@media (min-width: 992px) {
  .item {
    flex-basis: 20%;
  }
}
@media (min-width: 1200px) {
  .item {
    flex-basis: 16.6667%;
  }
}
</style>
