<!-- 文章裡的按鈕連結卡片。站內連結直接換頁，其他網站開新分頁；Instagram 的連結自動顯示 IG 圖示 -->
<template>
  <div class="cta-card p-4 text-center">
    <p v-if="link.title" class="h4 main-color-green-text">{{ link.title }}</p>
    <p v-if="link.desc" class="text-muted">{{ link.desc }}</p>
    <template v-if="target">
      <router-link v-if="target.path" :to="target.path" class="btn btn-primary px-4 py-2">
        <i class="bi bi-arrow-right me-2"></i>{{ text }}
      </router-link>
      <a v-else :href="target.href" target="_blank" rel="noopener noreferrer" class="btn btn-primary px-4 py-2">
        <img v-if="isInstagram" :src="instagramIcon" alt="Instagram" class="instagram me-2" />
        <i v-else class="bi bi-box-arrow-up-right me-2"></i>{{ text }}
      </a>
    </template>
  </div>
</template>

<script setup>
import { computed } from 'vue'
import { parseLink } from '@/utils/safeLink'
import instagramIcon from '@/assets/instagram.svg'

const props = defineProps({ link: { type: Object, required: true } })

const target = computed(() => parseLink(props.link.url))
const text = computed(() => props.link.text || '瞭解更多')
// instagr.am 與 ig.me 是 Instagram 自己的短網址
const isInstagram = computed(() => /(^|\.)(instagram\.com|instagr\.am|ig\.me)$/.test(new URL(target.value.href).hostname))
</script>

<style scoped>
.cta-card {
  background: #fff;
  border: 1px solid #e8f4f4;
  border-radius: 16px;
  box-shadow: 0 8px 20px rgba(0, 112, 120, 0.2);
}
.instagram {
  width: 1.5em;
  height: 1.5em;
}
</style>
