<!-- 健康文章的卡片。給 cover 時上方放封面圖，文章自己沒有圖就用 cover 這一張 -->
<template>
  <div class="card panel-link h-100 article-card">
    <img v-if="cover" :src="image.src" class="card-img-top cover" :style="{ objectPosition: `50% ${image.position}` }" alt="" loading="lazy" @error="broken = true" />
    <div class="card-body d-flex flex-column">
      <div class="d-flex align-items-center justify-content-between mb-2">
        <span class="badge rounded-pill bg-light main-color-green-text border">{{ article.categoryName }}</span>
        <span v-if="article.isPaidContent" class="badge rounded-pill bg-warning text-dark">付費</span>
      </div>
      <h3 class="h5 fw-bold main-color-green-text line-clamp-2">{{ article.title }}</h3>
      <p class="text-muted small flex-grow-1 line-clamp-3">{{ article.excerpt }}</p>
      <div class="d-flex align-items-center justify-content-between">
        <small class="text-muted">{{ formatDate(article.publishedDate) }}</small>
        <router-link :to="{ name: 'cnt-article-detail', params: { id: article.pageId } }" class="btn btn-sm btn-primary stretched-link">
          閱讀更多 →
        </router-link>
      </div>
    </div>
  </div>
</template>

<script setup>
import { computed, ref } from 'vue'
import { formatDate } from '@/utils/dateFormat'

const props = defineProps({
  article: { type: Object, required: true },
  /** { src, position }，見 utils/articleCovers */
  cover: { type: Object, default: null },
})

const broken = ref(false)
const image = computed(() => (props.article.coverImage && !broken.value ? { src: props.article.coverImage, position: '50%' } : props.cover))
</script>

<style scoped>
.article-card {
  overflow: hidden;
}
.cover {
  aspect-ratio: 16 / 9;
  object-fit: cover;
  background-color: var(--pale);
}
</style>
