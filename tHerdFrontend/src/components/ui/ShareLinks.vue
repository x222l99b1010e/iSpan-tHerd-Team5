<!-- 分享到社群與複製網址的按鈕。沒有給 path 時分享目前這一頁 -->
<template>
  <div class="share-links">
    <a v-for="target in targets" :key="target.name" :href="target.href" target="_blank" rel="noopener noreferrer" class="share" :title="target.hint" :aria-label="target.hint" @click="target.copy && copy()">
      <img :src="target.icon" alt="" />
    </a>
    <button type="button" class="share" title="分享或複製網址" aria-label="分享或複製網址" @click="share"><img :src="shareIcon" alt="" /></button>
  </div>
</template>

<script setup>
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import facebookIcon from '@/assets/facebook.svg'
import instagramIcon from '@/assets/instagram.svg'
import lineIcon from '@/assets/line.svg'
import shareIcon from '@/assets/share.svg'
import xIcon from '@/assets/x.svg'
import { toast } from '@/utils/sweetalert'

const props = defineProps({
  /** 站內的路徑，例如 / */
  path: { type: String, default: '' },
})

const route = useRoute()
/** 會員頁的網址可能帶著重設密碼的代碼，改成分享首頁 */
const url = computed(() => window.location.origin + (props.path || (route.path.startsWith('/user') ? '/' : route.fullPath)))

const targets = computed(() => {
  const link = encodeURIComponent(url.value)
  return [
    { name: 'LINE', icon: lineIcon, hint: '分享到 LINE', href: `https://social-plugins.line.me/lineit/share?url=${link}` },
    { name: 'Facebook', icon: facebookIcon, hint: '分享到 Facebook', href: `https://www.facebook.com/sharer/sharer.php?u=${link}` },
    // Instagram 沒有網頁的分享功能，先複製網址，打開之後再貼上
    { name: 'Instagram', icon: instagramIcon, hint: '複製網址並打開 Instagram', href: 'https://www.instagram.com/', copy: true },
    { name: 'X', icon: xIcon, hint: '分享到 X（Twitter）', href: `https://x.com/intent/post?url=${link}` },
  ]
})

async function copy() {
  try {
    await navigator.clipboard.writeText(url.value)
    toast('已複製網址')
  } catch {
    toast('無法複製網址，請從網址列複製', 'warning')
  }
}

/** 手機打開系統的分享選單，其他裝置複製網址 */
async function share() {
  if (!navigator.share) return copy()
  try {
    await navigator.share({ title: document.title, url: url.value })
  } catch (err) {
    // 使用者自己關掉分享選單不算失敗
    if (err.name !== 'AbortError') toast('無法分享，請從網址列複製網址', 'warning')
  }
}
</script>

<style scoped>
.share-links {
  display: flex;
  gap: 0.6rem;
}
/* 圓角的比例和圖示一樣 */
.share {
  position: relative;
  flex: 0 0 auto;
  width: var(--share-size, 34px);
  height: var(--share-size, 34px);
  padding: 0;
  background: none;
  border: 0;
  border-radius: 23.25%;
  box-shadow: 0 2px 5px rgba(0, 25, 31, 0.4);
  transition:
    box-shadow 0.2s ease,
    transform 0.2s ease;
}
.share img {
  display: block;
  width: 100%;
  height: 100%;
}
/* 上半部的反光與邊緣的亮線 */
.share::after {
  position: absolute;
  inset: 0;
  content: '';
  background: radial-gradient(120% 70% at 50% -12%, rgba(255, 255, 255, 0.42), rgba(255, 255, 255, 0.06) 70%, transparent 71%);
  border-radius: inherit;
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.45),
    inset 0 -1px 0 rgba(0, 0, 0, 0.22);
}
.share:hover {
  box-shadow: 0 6px 12px rgba(0, 25, 31, 0.45);
  transform: translateY(-2px) scale(1.06);
}
</style>
