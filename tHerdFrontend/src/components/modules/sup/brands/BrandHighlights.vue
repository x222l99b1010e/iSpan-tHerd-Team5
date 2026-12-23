<!-- 還沒有設定版面的品牌：重點說明在左，圖片在右 -->
<template>
  <section class="highlights row g-4 mx-0">
    <div :class="images.length ? 'col-lg-8' : 'col-12'">
      <div v-for="highlight in highlights" :key="highlight.title" class="mb-3">
        <h2 class="h4">{{ highlight.title }}</h2>
        <ul class="mb-0">
          <!-- eslint-disable-next-line vue/no-v-html -->
          <li v-for="(item, index) in highlight.items" :key="index" v-html="safeHtml(item)"></li>
        </ul>
      </div>
    </div>
    <div v-if="images.length" class="col-lg-4">
      <img v-for="url in images" :key="url" :src="url" :alt="brandName" class="image rounded" loading="lazy" />
    </div>
  </section>
</template>

<script setup>
import { safeHtml } from '@/utils/safeHtml'

defineProps({
  highlights: { type: Array, required: true },
  images: { type: Array, required: true },
  brandName: { type: String, required: true },
})
</script>

<style scoped>
.highlights {
  padding: 0 0.5rem 1.5rem;
  background: #f5f5f5;
  border-radius: 0.375rem;
}
ul {
  padding-left: 1.25rem;
}
li {
  padding: 0.25rem 0;
  line-height: 1.6;
}
li::marker {
  font-size: 1.2em;
  color: var(--brand);
}
.image {
  width: 100%;
  max-height: 500px;
  margin-bottom: 1rem;
  object-fit: contain;
}
</style>
