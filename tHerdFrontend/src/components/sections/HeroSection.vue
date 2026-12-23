<!-- 首頁輪播，內容由後台的廣告管理設定。滑鼠移到按鈕上或用鍵盤操作時先停住，也可以按暫停 -->
<template>
  <section v-if="slides.length" class="hero" aria-label="活動輪播" @focusin="stopOnKeyboard" @focusout="play">
    <div class="slides">
      <div v-for="(slide, i) in slides" :key="slide.id" class="row align-items-center g-0 slide" :class="{ active: i === index }" :inert="i !== index">
        <div class="col-lg-6 text px-4 px-lg-5" :style="{ '--accent': accentOf(slide.title) }">
          <h2 class="display-4 fw-bold mb-4">{{ slide.title }}</h2>
          <p class="lead mb-4">{{ slide.description }}</p>
          <button v-if="slide.buttonText && parseLink(slide.link)" type="button" class="btn btn-lg px-4 action" @pointerenter="stop" @pointerleave="play" @click="openLink(slide.link)">
            <i class="bi bi-cart3 me-2"></i>{{ slide.buttonText }}
          </button>
        </div>
        <div class="col-lg-6">
          <img v-if="slide.imageUrl" :src="slide.imageUrl" alt="" class="picture" />
        </div>
      </div>
    </div>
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
/** 依標題的關鍵字換文字顏色，都沒有時用網站主色 */
const ACCENTS = [
  { words: ['生日', '節慶', '聖誕'], color: 'rgb(178, 34, 34)' },
  { words: ['新客', '首購'], color: 'rgb(180, 83, 9)' },
  { words: ['免運', '運費'], color: 'rgb(146, 97, 10)' },
  { words: ['中秋', '專屬'], color: 'rgb(123, 92, 168)' },
  { words: ['限時', '活動'], color: 'rgb(40, 105, 158)' },
]
const accentOf = (title) => ACCENTS.find(({ words }) => words.some((word) => title?.includes(word)))?.color ?? 'rgb(0, 112, 131)'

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
  max-width: 1400px;
  padding-bottom: 2.5rem;
  margin: 0 auto;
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
.text {
  color: var(--accent);
}
.action {
  color: #fff;
  background: var(--accent);
}
.action:hover {
  color: #fff;
  background: var(--accent);
  filter: brightness(1.1);
}
.picture {
  display: block;
  width: 100%;
  aspect-ratio: 8 / 5; /* 廣告圖的比例，才不會切到圖上的字 */
  object-fit: contain;
}

.dots {
  position: absolute;
  bottom: 0;
  left: 50%;
  display: flex;
  align-items: center;
  transform: translateX(-50%);
}
.pause {
  width: 28px;
  height: 28px;
  padding: 0;
  color: #5c636a;
  background: none;
  border: none;
}
.dot {
  width: 28px;
  height: 28px;
  padding: 8px;
  background: #b3bcc2 content-box;
  border: none;
  border-radius: 50%;
}
.dot.active {
  background-color: var(--main-color);
}

@media (max-width: 991.98px) {
  .text {
    padding: 1.5rem 0;
  }
}
</style>
