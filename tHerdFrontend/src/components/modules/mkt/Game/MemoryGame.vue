<!-- 翻牌記憶遊戲。牌面與分數都在後端，畫面只拿得到翻開的牌 -->
<template>
  <div ref="root" class="memory-game">
    <h1 class="game-title">翻牌記憶遊戲</h1>

    <div v-if="phase === 'loading'" class="py-5">
      <div class="spinner-border main-color-green-text" role="status"><span class="visually-hidden">載入中</span></div>
    </div>

    <div v-else-if="phase === 'error'" class="py-4">
      <p class="hint">{{ errorText }}</p>
      <button type="button" class="btn btn-primary" @click="retry">{{ retryText }}</button>
    </div>

    <div v-else-if="phase === 'ready'" class="py-5">
      <p class="hint">限時 {{ playSeconds }} 秒，配對越多優惠越大，每天可以玩一次</p>
      <button type="button" class="btn btn-primary fs-5" @click="prepareStart">開始遊戲</button>
    </div>

    <div v-else-if="phase === 'countdown'" class="countdown">{{ countdown > 0 ? countdown : 'GO!' }}</div>

    <template v-else-if="phase === 'playing'">
      <p class="hint d-flex justify-content-center gap-4">
        <span role="timer">剩餘時間：{{ secondsLeft }} 秒</span>
        <span>分數：{{ score }}</span>
      </p>
      <div class="grid">
        <GameCard
          v-for="(card, index) in cards"
          :key="index"
          :image="card.image"
          :is-flipped="card.flipped"
          :is-matched="card.matched"
          @flip="flip(index)"
        />
      </div>
    </template>

    <div v-else class="result">
      <p class="hint">今天的成績：<strong>{{ score }}</strong> 分</p>
      <template v-if="reward">
        <p class="hint">{{ reward.isReceived ? '這張獎勵券您已經領過了' : '恭喜獲得優惠券' }}</p>
        <CouponCard class="text-start" :coupon="reward" :dimmed="reward.isReceived" :disabled="claimingId !== null" @claim="claim" />
      </template>
      <p v-else class="hint">{{ score > 0 ? '這個分數的獎勵券目前沒有開放' : '這次沒有配對成功' }}</p>
      <p class="text-muted mt-3">明天可以再來挑戰</p>
      <router-link class="btn btn-primary" :to="{ name: 'home' }">回首頁</router-link>
    </div>
  </div>
</template>

<script setup>
import { nextTick, onBeforeUnmount, onMounted, ref, useTemplateRef } from 'vue'
import { http, errorText as messageOf } from '@/api/http'
import CouponCard from '@/components/modules/mkt/CouponCard.vue'
import { useCouponClaim } from '@/composables/useCouponClaim'
import GameCard from './GameCard.vue'

const MISS_SHOW_MS = 800
const SINGLE_CARD_MS = 3000
const FLIP_MS = 600

const root = useTemplateRef('root')
const phase = ref('loading')
const playSeconds = ref(30)
const secondsLeft = ref(0)
const countdown = ref(3)
const score = ref(0)
const cards = ref([])
const reward = ref(null)
const errorText = ref('')
const retryText = ref('')
const { claimingId, claim } = useCouponClaim()

let retryAction = null
let endsAt = 0
let ticking = null
let covering = null
let isBusy = false
let isLeft = false

const CARD_IMAGES = 10
const imageOf = (number) => `/images/Game/game${String(number).padStart(2, '0')}.webp`
const wait = (ms) => new Promise((resolve) => setTimeout(resolve, ms))

/** 先把牌面都載好，翻開才不會是空白的。載不到的圖不擋遊戲 */
const imagesReady = Promise.allSettled(
  Array.from({ length: CARD_IMAGES }, (_, i) => {
    const image = new Image()
    image.src = imageOf(i + 1)
    return image.decode()
  }),
)

onMounted(loadToday)
onBeforeUnmount(() => {
  isLeft = true
  stopTimers()
})

function stopTimers() {
  clearInterval(ticking)
  clearTimeout(covering)
}

/** 讀取失敗時停在這個畫面，可以再送一次 */
async function send(request, fallback, retryLabel, action) {
  try {
    const { data } = await request()
    if (!isLeft) show(data.data)
  } catch (err) {
    console.error(fallback, err)
    if (isLeft) return
    errorText.value = messageOf(err, fallback)
    retryText.value = retryLabel
    retryAction = action
    phase.value = 'error'
  }
}

function retry() {
  phase.value = 'loading'
  retryAction()
}

function loadToday() {
  return send(() => http.get('/mkt/game'), '遊戲讀取失敗，請稍後再試', '重新讀取', loadToday)
}
function start() {
  return send(() => http.post('/mkt/game/start'), '遊戲沒有開始，請稍後再試', '重新讀取', loadToday)
}
function finish() {
  return send(() => http.post('/mkt/game/finish'), '成績還沒有送出', '重新送出', finish)
}

function show(game) {
  score.value = game.score
  if (game.status === 'ready') playSeconds.value = game.playSeconds
  if (game.status === 'finished') reward.value = game.reward
  if (game.status === 'playing') {
    cards.value = game.cards.map((image) => ({ image: image && imageOf(image), flipped: false, matched: image !== null }))
    isBusy = false
    startClock(game.secondsLeft)
    // 標題捲到頁首下面，牌的大小是照這個位置剩下的高度算的
    nextTick(() => root.value.scrollIntoView())
  }
  phase.value = game.status
}

async function prepareStart() {
  phase.value = 'countdown'
  for (countdown.value = 3; countdown.value >= 0; countdown.value--) {
    await wait(1000)
    if (isLeft) return
  }
  phase.value = 'loading'
  await imagesReady
  if (!isLeft) start()
}

function startClock(seconds) {
  endsAt = Date.now() + seconds * 1000
  const tick = () => {
    secondsLeft.value = Math.max(0, Math.ceil((endsAt - Date.now()) / 1000))
    if (Date.now() >= endsAt) end()
  }
  stopTimers()
  ticking = setInterval(tick, 200)
  tick()
}

function end() {
  stopTimers()
  isBusy = true
  phase.value = 'loading'
  finish()
}

async function flip(index) {
  if (isBusy || phase.value !== 'playing') return
  isBusy = true
  clearTimeout(covering)
  try {
    const { data } = await http.post(`/mkt/game/flip/${index}`)
    if (isLeft || phase.value !== 'playing') return
    await apply(index, data.data)
  } catch (err) {
    // 時間到的那一瞬間翻的牌不算，由倒數結束去結算
    console.warn('這次翻牌沒有成功', err)
  } finally {
    if (phase.value === 'playing') isBusy = false
  }
}

async function apply(index, result) {
  const card = cards.value[index]
  card.image = imageOf(result.image)
  card.flipped = true
  score.value = result.score

  if (result.pairIndex === null) {
    // 只有這一張是翻開的，過一段時間自動蓋回去
    cards.value.forEach((other) => (other.flipped = other === card))
    covering = setTimeout(() => cover(card), SINGLE_CARD_MS)
    return
  }
  const pair = cards.value[result.pairIndex]
  pair.flipped = true
  if (result.isMatch) {
    card.matched = pair.matched = true
    if (result.isClear) {
      await wait(FLIP_MS)
      if (!isLeft && phase.value === 'playing') end()
    }
    return
  }
  await wait(MISS_SHOW_MS)
  cover(card)
  cover(pair)
}

function cover(card) {
  if (!card.matched) card.flipped = false
}
</script>

<style scoped>
.memory-game {
  max-width: 640px;
  margin: 0 auto;
  padding: 0 12px 20px;
  text-align: center;
}
.hint {
  font-size: 1.4rem;
  color: var(--main-color);
}
.countdown {
  font-size: 80px;
  color: var(--main-color);
  font-weight: bold;
  animation: zoom 1s ease-in-out infinite;
}
@keyframes zoom {
  0%,
  100% {
    transform: scale(1);
    opacity: 1;
  }
  50% {
    transform: scale(1.4);
    opacity: 0.7;
  }
}
/* 整副牌要在一個畫面裡放得下，不用邊倒數邊捲動。--heading 是標題與剩餘時間的高度，1.4 是牌的高寬比 */
.grid {
  --columns: 5;
  --rows: 4;
  --gap: 12px;
  --heading: 150px;
  --room: calc(100svh - var(--header-height) - 16px - var(--heading) - var(--gap) * var(--rows));
  display: grid;
  grid-template-columns: repeat(var(--columns), minmax(0, clamp(44px, var(--room) / var(--rows) / 1.4, 110px)));
  gap: var(--gap);
  justify-content: center;
}
.result {
  max-width: 480px;
  margin: 0 auto;
}
/* 標題的反光效果 */
.game-title {
  font-size: 2.8rem;
  font-weight: 700;
  background: linear-gradient(
    120deg,
    rgb(0, 90, 110) 0%,
    rgb(0, 135, 150) 30%,
    rgb(0, 180, 190) 45%,
    var(--main-color) 60%,
    rgb(0, 90, 110) 100%
  );
  background-size: 300% 300%;
  background-clip: text;
  -webkit-background-clip: text;
  -webkit-text-fill-color: transparent;
  animation: teal-reflect 2.2s linear infinite;
}
@keyframes teal-reflect {
  0% {
    background-position: 200% 0;
  }
  100% {
    background-position: -200% 0;
  }
}
@media (max-width: 576px) {
  .grid {
    --columns: 4;
    --rows: 5;
    --gap: 8px;
    --heading: 115px;
  }
  .game-title {
    font-size: 2rem;
  }
}
@media (prefers-reduced-motion: reduce) {
  .game-title,
  .countdown {
    animation: none;
  }
}
</style>
