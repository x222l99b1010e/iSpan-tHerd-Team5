<!-- 文章裡的按鈕連結卡片。站內連結直接換頁，其他網站開新分頁 -->
<template>
  <div class="cta-card p-4 text-center">
    <p v-if="link.title" class="h4 main-color-green-text">{{ link.title }}</p>
    <p v-if="link.desc" class="text-muted">{{ link.desc }}</p>
    <template v-if="target">
      <router-link v-if="target.path" :to="target.path" class="btn teal-reflect-button px-4 py-2">
        <i class="bi bi-arrow-right me-2"></i>{{ text }}
      </router-link>
      <a v-else :href="target.href" target="_blank" rel="noopener noreferrer" class="btn teal-reflect-button px-4 py-2">
        <i v-if="isInstagram" class="bi bi-instagram instagram me-2"></i>
        <i v-else class="bi bi-box-arrow-up-right me-2"></i>{{ text }}
      </a>
    </template>
  </div>
</template>

<script setup>
import { computed } from 'vue'
import { parseLink } from '@/utils/safeLink'

const props = defineProps({ link: { type: Object, required: true } })

const target = computed(() => parseLink(props.link.url))
const text = computed(() => props.link.text || '瞭解更多')
const isInstagram = computed(() => /(^|\.)instagram\.com$/.test(new URL(target.value.href).hostname))
</script>

<style scoped>
.cta-card {
  background: #fff;
  border: 1px solid #e8f4f4;
  border-radius: 16px;
  box-shadow: 0 8px 20px rgba(0, 112, 120, 0.2);
}
.instagram {
  display: inline-block;
  padding: 0 4px;
  background: linear-gradient(135deg, #feda75, #fa7e1e 25%, #d62976 50%, #962fbf 75%, #4f5bd5);
  border-radius: 6px;
}
</style>
