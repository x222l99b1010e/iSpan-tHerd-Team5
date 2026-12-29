<!-- 健康中心首頁 -->
<template>
  <div>
    <section class="hero rounded-3 text-white px-4 px-lg-5">
      <h1 class="display-5 fw-bold">健康中心</h1>
      <p class="lead fw-bold mb-3">探索健康知識，認識食材營養</p>
      <p class="hero-text mb-0">閱讀健康文章，也可以查詢食材的營養成分，用圖表比較不同食材的差異。</p>
    </section>

    <section class="pt-5">
      <SectionHeading title="營養分析" />
      <NutritionTools />
    </section>

    <section class="py-5">
      <SectionHeading title="最新健康文章">
        <router-link :to="{ name: 'cnt-articles' }" class="btn btn-sm btn-outline-primary">查看全部</router-link>
      </SectionHeading>
      <p v-if="errorMessage" class="text-center py-5">
        <span class="text-danger d-block mb-3">{{ errorMessage }}</span>
        <button type="button" class="btn btn-primary" @click="load">重新載入</button>
      </p>
      <p v-else-if="!articles" class="text-center text-muted py-5">文章載入中…</p>
      <p v-else-if="!articles.length" class="text-center text-muted py-5">目前還沒有文章</p>
      <div v-else class="row g-4">
        <div v-for="(article, index) in articles" :key="article.pageId" class="col-12 col-md-6 col-xl-4">
          <ArticleCard :article="article" :cover="covers[index]" />
        </div>
      </div>
    </section>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { errorText } from '@/api/http'
import { getLatestArticles } from '@/api/modules/cnt/articles'
import ArticleCard from '@/components/modules/cnt/ArticleCard.vue'
import NutritionTools from '@/components/modules/cnt/nutrition/NutritionTools.vue'
import SectionHeading from '@/components/ui/SectionHeading.vue'
import { randomCovers } from '@/utils/articleCovers'

const LATEST_COUNT = 9

/** 每次進到這一頁都重新挑 */
const covers = randomCovers(LATEST_COUNT)
const articles = ref(null)
const errorMessage = ref('')

async function load() {
  errorMessage.value = ''
  try {
    articles.value = await getLatestArticles(LATEST_COUNT)
  } catch (error) {
    errorMessage.value = errorText(error, '文章讀取失敗，請稍後再試')
  }
}
load()
</script>

<style scoped>
/* 字的後面蓋深一點才看得清楚，右邊露出植物；圖片讀不到時仍然有底色 */
.hero {
  padding-top: 4rem;
  padding-bottom: 4rem;
  background:
    linear-gradient(90deg, var(--ink), var(--main-color-dark) 42%, rgba(0, 90, 106, 0.4) 74%, rgba(17, 128, 106, 0.25)),
    url('https://images.unsplash.com/photo-1501004318641-b39e6451bec6?q=80&w=1920&auto=format&fit=crop') right 62% / 62% auto no-repeat,
    var(--main-color);
}
.hero-text {
  max-width: 30rem;
  text-wrap: balance;
}
@media (max-width: 767.98px) {
  .hero {
    background:
      linear-gradient(120deg, rgba(2, 63, 75, 0.92), rgba(0, 112, 131, 0.86)),
      url('https://images.unsplash.com/photo-1501004318641-b39e6451bec6?q=80&w=1920&auto=format&fit=crop') center / cover no-repeat;
  }
}
</style>
