<!-- 首頁的彈出廣告，有好幾則時隨機放一則，打開網站後只跳一次。Esc、右上角與「今日不再顯示」都可以關 -->
<template>
  <dialog v-if="ad" ref="dialog" class="ad-popup" :aria-label="ad.title || '廣告'" @click.self="close">
    <button type="button" class="close" aria-label="關閉廣告" @click="close"><i class="bi bi-x-lg"></i></button>
    <component :is="parseLink(ad.link) ? 'button' : 'div'" type="button" class="picture" @click="open">
      <img :src="ad.imageUrl" :alt="ad.title || '廣告'" />
    </component>
    <button type="button" class="dismiss" @click="dismissToday">今日不再顯示</button>
  </dialog>
</template>

<script>
/** 這次打開網站已經跳過了；重新整理才會再跳 */
let shown = false
</script>

<script setup>
import { nextTick, onMounted, onUnmounted, ref, useTemplateRef } from 'vue'
import { getAds } from '@/api/modules/mkt/ads'
import { useOpenLink } from '@/composables/useOpenLink'
import { formatDate } from '@/utils/dateFormat'
import { parseLink } from '@/utils/safeLink'

const DISMISS_KEY = 'popupDismissDate'
const today = () => formatDate(new Date())

const openLink = useOpenLink()
const dialog = useTemplateRef('dialog')
const ad = ref(null)

let left = false
onUnmounted(() => (left = true))
onMounted(async () => {
  if (shown || localStorage.getItem(DISMISS_KEY) === today()) return
  // 讀不到廣告就不顯示
  const ads = (await getAds('Popup').catch(() => [])).filter((item) => item.imageUrl)
  if (left || !ads.length) return
  shown = true
  ad.value = ads[Math.floor(Math.random() * ads.length)]
  await nextTick()
  dialog.value?.showModal()
})

const close = () => dialog.value.close()
function open() {
  if (!parseLink(ad.value.link)) return
  close()
  openLink(ad.value.link)
}
function dismissToday() {
  localStorage.setItem(DISMISS_KEY, today())
  close()
}
</script>

<style scoped>
.ad-popup {
  width: fit-content;
  max-width: 90vw;
  max-height: 95vh;
  padding: 0;
  margin: auto;
  text-align: center;
  background: transparent;
  border: none;
}
.ad-popup::backdrop {
  background: rgba(0, 0, 0, 0.5);
}
.picture {
  display: block;
  padding: 0;
  background: none;
  border: none;
}
.picture img {
  display: block;
  max-width: min(90vw, 1300px);
  max-height: 80vh;
  object-fit: contain;
}
.close {
  position: absolute;
  top: 10px;
  right: 10px;
  width: 40px;
  height: 40px;
  color: #fff;
  background: rgba(0, 0, 0, 0.5);
  border: none;
  border-radius: var(--radius-sm);
}
.close:hover {
  background: rgba(0, 0, 0, 0.8);
}
.dismiss {
  padding: 6px 16px;
  margin: 8px 0;
  font-size: 0.9rem;
  color: #fff;
  background: var(--main-color);
  border: 1px solid #fff;
  border-radius: var(--radius-sm);
}
.dismiss:hover {
  background: var(--main-color-dark);
}
</style>
