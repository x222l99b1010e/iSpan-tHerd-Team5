<!-- 首頁輪播，內容由後台的廣告管理設定。滑鼠移上去或用鍵盤操作時暫停 -->
<template>
  <section v-if="slides.length" class="hero" aria-label="活動輪播" @mouseenter="stop" @mouseleave="play" @focusin="stop" @focusout="play">
    <transition name="fade" mode="out-in">
      <div :key="slide.id" class="row align-items-center g-0 slide">
        <div class="col-lg-6 text px-4 px-lg-5" :style="{ '--accent': accentOf(slide.title) }">
          <h2 class="display-4 fw-bold mb-4">{{ slide.title }}</h2>
          <p class="lead mb-4">{{ slide.description }}</p>
          <button v-if="slide.buttonText && parseLink(slide.link)" type="button" class="btn btn-lg px-4 action" @click="openLink(slide.link)">
            <i class="bi bi-cart3 me-2"></i>{{ slide.buttonText }}
          </button>
        </div>
        <div class="col-lg-6">
          <img v-if="slide.imageUrl" :src="slide.imageUrl" alt="" class="picture" />
        </div>
      </div>
    </transition>
    <div v-if="slides.length > 1" class="dots">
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
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { getAds } from '@/api/modules/mkt/ads'
import { useOpenLink } from '@/composables/useOpenLink'
import { parseLink } from '@/utils/safeLink'

const INTERVAL = 4000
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
const slide = computed(() => slides.value[index.value])

// 系統設定「減少動態效果」的人不自動輪播
const canPlay = !window.matchMedia('(prefers-reduced-motion: reduce)').matches
let timer
function stop() {
  clearInterval(timer)
}
function play() {
  stop()
  if (canPlay) timer = setInterval(() => slides.value.length && (index.value = (index.value + 1) % slides.value.length), INTERVAL)
}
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
.slide {
  min-height: 60vh;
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
  height: 60vh;
  object-fit: cover;
}

.dots {
  position: absolute;
  bottom: 0;
  left: 50%;
  display: flex;
  transform: translateX(-50%);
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
  background-color: #007083;
}

.fade-enter-active,
.fade-leave-active {
  transition: opacity 0.4s ease;
}
.fade-enter-from,
.fade-leave-to {
  opacity: 0;
}

@media (max-width: 991.98px) {
  .slide {
    min-height: 0;
  }
  .text {
    padding: 1.5rem 0;
  }
  .picture {
    height: 40vh;
  }
}
</style>
