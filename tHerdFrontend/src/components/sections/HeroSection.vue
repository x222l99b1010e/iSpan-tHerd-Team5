<!-- 首頁輪播，內容由後台的廣告管理設定。滑鼠移到按鈕上或用鍵盤操作時先停住，也可以按暫停 -->
<template>
  <section v-if="slides.length" class="hero deep-panel" aria-label="活動輪播" @focusin="stopOnKeyboard" @focusout="play">
    <div class="container slides">
      <div v-for="(slide, i) in slides" :key="slide.id" class="row align-items-center g-4 g-lg-5 slide" :class="{ active: i === index }" :style="{ '--accent': accentOf(slide.title) }" :inert="i !== index">
        <div class="col-lg-6">
          <h2 class="title mb-3 mb-lg-4">{{ slide.title }}</h2>
          <p class="lead mb-4">{{ slide.description }}</p>
          <button v-if="slide.buttonText && parseLink(slide.link)" type="button" class="btn btn-lg px-4 action" @pointerenter="stop" @pointerleave="play" @click="openLink(slide.link)">
            <i class="bi bi-cart3 me-2"></i>{{ slide.buttonText }}
          </button>
        </div>
        <div class="col-lg-6">
          <div v-if="slide.imageUrl" class="frame"><img :src="slide.imageUrl" alt="" class="picture" /></div>
        </div>
      </div>
    </div>
    <div class="ruler" aria-hidden="true"></div>
    <div v-if="slides.length > 1" class="dots" @pointerenter="stop" @pointerleave="play">
      <button v-if="canPlay" type="button" class="pause" :aria-label="paused ? '繼續播放' : '暫停播放'" @click="paused = !paused">
        <i class="bi" :class="paused ? 'bi-play-fill' : 'bi-pause-fill'"></i>
      </button>
      <button
        v-for="(item, i) in slides"
        :key="item.id"
        type="button"
        class="dot"
        :class="{ active: i === index }"
        :aria-label="`第 ${i + 1} 則：${item.title}`"
        :aria-current="i === index ? 'true' : null"
        @click="index = i"
      ></button>
    </div>
  </section>
</template>

<script setup>
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { getAds } from '@/api/modules/mkt/ads'
import { useOpenLink } from '@/composables/useOpenLink'
import { parseLink } from '@/utils/safeLink'

/** 一則停多久（毫秒） */
const INTERVAL = 3000
/** 依標題的關鍵字換按鈕與外框的顏色，都沒有時用面板的亮色。底色是深的，所以都用淺色 */
const ACCENTS = [
  { words: ['生日', '節慶', '聖誕'], color: 'rgb(255, 158, 150)' },
  { words: ['新客', '首購'], color: 'rgb(255, 190, 120)' },
  { words: ['免運', '運費'], color: 'rgb(250, 214, 110)' },
  { words: ['中秋', '專屬'], color: 'rgb(211, 190, 255)' },
  { words: ['限時', '活動'], color: 'rgb(150, 205, 255)' },
]
const accentOf = (title) => ACCENTS.find(({ words }) => words.some((word) => title?.includes(word)))?.color ?? 'var(--glow)'

const openLink = useOpenLink()
const slides = ref([])
const index = ref(0)

// 系統設定「減少動態效果」的人不自動輪播
const canPlay = !window.matchMedia('(prefers-reduced-motion: reduce)').matches
const paused = ref(false)
let timer
function stop() {
  clearInterval(timer)
}
/** 滑鼠點過的按鈕也會取得焦點，那時不用停 */
function stopOnKeyboard({ target }) {
  if (target.matches(':focus-visible')) stop()
}
function play() {
  stop()
  if (canPlay && !paused.value) timer = setInterval(() => slides.value.length && (index.value = (index.value + 1) % slides.value.length), INTERVAL)
}
watch(paused, play)
onMounted(play)
onBeforeUnmount(stop)

// 讀不到輪播時整區不顯示
getAds('Carousel').then((list) => (slides.value = list), () => {})
</script>

<style scoped>
.hero {
  position: relative;
  padding: 2.75rem 0 3.75rem;
}
/* 每一則疊在同一格，換下一則時高度不會跳動，圖片也已經先載好 */
.slides {
  display: grid;
}
.slide {
  grid-area: 1 / 1;
  visibility: hidden;
  opacity: 0;
  transition:
    opacity 0.4s ease,
    visibility 0.4s;
}
.slide.active {
  visibility: visible;
  opacity: 1;
}
.title {
  font-size: clamp(2rem, 1rem + 3.2vw, 3.4rem);
  font-weight: 700;
  line-height: 1.15;
  color: #fff;
}
.title::before {
  display: block;
  width: 56px;
  height: 4px;
  margin-bottom: 1.25rem;
  content: '';
  background: var(--accent);
}
.action,
.action:hover {
  font-weight: 700;
  color: var(--ink);
  background: linear-gradient(135deg, color-mix(in srgb, var(--accent) 45%, #fff), var(--accent) 60%);
  border: 0;
}
.action:hover {
  filter: brightness(1.06);
}
/* 圖片左上與右下的角框 */
.frame {
  position: relative;
  padding: 14px;
}
.frame::before,
.frame::after {
  position: absolute;
  width: 34px;
  height: 34px;
  content: '';
  border: 2px solid var(--accent);
}
.frame::before {
  top: 0;
  left: 0;
  border-width: 2px 0 0 2px;
}
.frame::after {
  right: 0;
  bottom: 0;
  border-width: 0 2px 2px 0;
}
.picture {
  display: block;
  width: 100%;
  aspect-ratio: 8 / 5; /* 廣告圖的比例，才不會切到圖上的字 */
  object-fit: contain;
}

.ruler {
  position: absolute;
  right: 0;
  bottom: 0;
  left: 0;
  color: rgba(95, 211, 224, 0.5);
}
.dots {
  position: absolute;
  bottom: 18px;
  left: 50%;
  display: flex;
  align-items: center;
  transform: translateX(-50%);
}
.pause {
  width: 28px;
  height: 28px;
  padding: 0;
  color: #9fd3da;
  background: none;
  border: none;
}
.dot {
  width: 40px;
  height: 28px;
  padding: 12px 4px;
  background: rgba(159, 211, 218, 0.5) content-box;
  border: none;
}
.dot.active {
  background-color: var(--glow);
}

@media (max-width: 991.98px) {
  .hero {
    padding-top: 1.5rem;
  }
}
</style>
