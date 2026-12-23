<!-- 品牌頁最上面的橫幅。連到其他網站時先說明再打開新分頁 -->
<template>
  <component :is="link ? 'a' : 'div'" :href="link?.href" class="banner" @click="open">
    <img :src="url" :alt="brandName" />
    <span v-if="link" class="tip"><i class="bi" :class="link.path ? 'bi-arrow-right' : 'bi-box-arrow-up-right'"></i>{{ link.path ? '查看內容' : '前往外部網站' }}</span>
  </component>
</template>

<script setup>
import { computed } from 'vue'
import { useOpenLink } from '@/composables/useOpenLink'
import { confirm } from '@/utils/sweetalert'
import { parseLink } from '@/utils/safeLink'

const props = defineProps({
  url: { type: String, required: true },
  brandName: { type: String, required: true },
  linkUrl: { type: String, default: null },
})

const openLink = useOpenLink()
const link = computed(() => parseLink(props.linkUrl))

async function open(event) {
  if (!link.value) return
  event.preventDefault()
  const { href, path } = link.value
  if (path || (await confirm(`${href}\n外部網站的隱私政策與安全性和 tHerd 不同，會在新分頁打開。`, '您正要離開 tHerd'))) openLink(href)
}
</script>

<style scoped>
.banner {
  position: relative;
  display: block;
  max-height: 350px;
  overflow: hidden;
  border-radius: 0.25rem;
}
.banner img {
  width: 100%;
  height: auto;
  transition: transform 0.3s ease;
}
a.banner:hover img {
  transform: scale(1.02);
}
.tip {
  position: absolute;
  right: 12px;
  bottom: 12px;
  display: flex;
  gap: 6px;
  padding: 4px 10px;
  font-size: 0.85rem;
  color: var(--on-brand);
  background: var(--brand);
  border-radius: 6px;
  box-shadow: 0 3px 10px rgba(0, 0, 0, 0.2);
}
</style>
