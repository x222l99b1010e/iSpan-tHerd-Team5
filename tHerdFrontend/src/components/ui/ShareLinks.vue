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
import gmailIcon from '@/assets/gmail.svg'
import instagramIcon from '@/assets/instagram.svg'
import lineIcon from '@/assets/line.svg'
import linkedinIcon from '@/assets/linkedin.svg'
import shareIcon from '@/assets/share.svg'
import telegramIcon from '@/assets/telegram.svg'
import threadsIcon from '@/assets/threads.svg'
import whatsappIcon from '@/assets/whatsapp.svg'
import xIcon from '@/assets/x.svg'
import { copyText } from '@/utils/clipboard'
import { toast } from '@/utils/sweetalert'

const MAIL_SUBJECT = encodeURIComponent('跟您分享 tHerd 的這一頁')

const props = defineProps({
  /** 站內的路徑，例如 / */
  path: { type: String, default: '' },
})

const route = useRoute()
/** 會員頁要登入自己的帳號才看得到，改成分享首頁 */
const url = computed(() => window.location.origin + (props.path || (route.path.startsWith('/user') ? '/' : route.fullPath)))

const targets = computed(() => {
  const link = encodeURIComponent(url.value)
  return [
    { name: 'LINE', icon: lineIcon, hint: '分享到 LINE', href: `https://social-plugins.line.me/lineit/share?url=${link}` },
    { name: 'Facebook', icon: facebookIcon, hint: '分享到 Facebook', href: `https://www.facebook.com/sharer/sharer.php?u=${link}` },
    // Instagram 沒有網頁的分享功能，先複製網址，打開之後再貼上
    { name: 'Instagram', icon: instagramIcon, hint: '複製網址並打開 Instagram', href: 'https://www.instagram.com/', copy: true },
    { name: 'Threads', icon: threadsIcon, hint: '分享到 Threads', href: `https://www.threads.com/intent/post?url=${link}` },
    { name: 'X', icon: xIcon, hint: '分享到 X（Twitter）', href: `https://x.com/intent/post?url=${link}` },
    { name: 'Telegram', icon: telegramIcon, hint: '分享到 Telegram', href: `https://t.me/share/url?url=${link}` },
    { name: 'WhatsApp', icon: whatsappIcon, hint: '分享到 WhatsApp', href: `https://wa.me/?text=${link}` },
    { name: 'LinkedIn', icon: linkedinIcon, hint: '分享到 LinkedIn', href: `https://www.linkedin.com/sharing/share-offsite/?url=${link}` },
    { name: 'Gmail', icon: gmailIcon, hint: '用 Gmail 寄給朋友', href: `https://mail.google.com/mail/?view=cm&fs=1&su=${MAIL_SUBJECT}&body=${link}` },
  ]
})

const copy = () => copyText(url.value, { done: '已複製網址', failed: '無法複製網址，請從網址列複製' })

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
/* 一排放幾個用 --share-columns 指定；總共 10 個，用 10 或 5 才會整齊。地方不夠時圖示跟著縮小 */
.share-links {
  display: grid;
  flex: 0 0 auto;
  grid-template-columns: repeat(var(--share-columns, 10), minmax(0, var(--share-size, 34px)));
  gap: 0.6rem;
}
/* 圓角的比例和圖示一樣 */
.share {
  position: relative;
  width: 100%;
  aspect-ratio: 1;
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
