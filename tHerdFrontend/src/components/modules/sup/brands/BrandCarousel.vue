<!-- 品牌輪播。ranked 時前三名標獎盃，其他標名次 -->
<template>
  <div class="brand-carousel" @mouseenter="stop" @mouseleave="play" @focusin="stop" @focusout="play">
    <button type="button" class="arrow" aria-label="往前" @click="step(-1)"><i class="bi bi-chevron-left"></i></button>
    <ul ref="track" class="track list-unstyled mb-0">
      <li v-for="(brand, index) in brands" :key="brand.brandId" class="item">
        <router-link :to="toBrandSlug(brand.brandName, brand.brandId)" class="brand-link">
          <span v-if="ranked" class="rank" :class="RANKS[index]?.color">
            <i v-if="RANKS[index]" class="bi" :class="RANKS[index].icon"></i>
            <template v-else>{{ index + 1 }}</template>
          </span>
          <img :src="brand.logoUrl || FALLBACK_LOGO" alt="" loading="lazy" @error="useFallback" />
          <span class="brand-name">{{ brand.brandName }}</span>
        </router-link>
      </li>
    </ul>
    <button type="button" class="arrow" aria-label="往後" @click="step(1)"><i class="bi bi-chevron-right"></i></button>
  </div>
</template>

<script setup>
import { onBeforeUnmount, onMounted, useTemplateRef } from 'vue'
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
let timer
function stop() {
  clearInterval(timer)
}
function play() {
  stop()
  if (canPlay) timer = setInterval(() => step(1), INTERVAL)
}
onMounted(play)
onBeforeUnmount(stop)
</script>

<style scoped>
.brand-carousel {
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
  color: #2c3e50;
  text-align: center;
  text-decoration: none;
  background: #fff;
  border: 1px solid #e5e9ef;
  border-radius: 12px;
  box-shadow: 0 2px 8px rgba(0, 0, 0, 0.04);
  transition: all 0.3s ease;
}
.brand-link:hover {
  border-color: #007083;
  box-shadow: 0 4px 12px rgba(0, 112, 131, 0.25);
  transform: translateY(-3px);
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
  right: 8px;
  display: flex;
  align-items: center;
  justify-content: center;
  width: 26px;
  height: 26px;
  font-size: 0.8rem;
  font-weight: 700;
  color: #007083;
  background: #d3f0f3;
  border-radius: 50%;
}
.rank.gold,
.rank.silver,
.rank.bronze {
  font-size: 1.3rem;
  background: none;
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

.arrow {
  flex: 0 0 auto;
  width: 40px;
  height: 40px;
  color: #007083;
  background: #fff;
  border: none;
  border-radius: 50%;
  box-shadow: 0 2px 8px rgba(0, 0, 0, 0.15);
  transition: all 0.2s ease;
}
.arrow:hover {
  color: #fff;
  background: #007083;
}

@media (max-width: 575.98px) {
  .arrow {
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
