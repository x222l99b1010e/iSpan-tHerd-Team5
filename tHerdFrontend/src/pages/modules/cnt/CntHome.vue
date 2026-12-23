<!-- 健康中心首頁 -->
<template>
  <div>
    <section class="hero rounded-3 text-center text-white py-5 px-3">
      <h1 class="display-5 fw-bold">健康中心</h1>
      <p class="lead fw-bold mb-3">探索健康知識，認識食材營養</p>
      <p class="hero-text mx-auto mb-0">閱讀健康文章，也可以查詢食材的營養成分，用圖表比較不同食材的差異。</p>
    </section>

    <section class="py-5">
      <div class="d-flex align-items-center mb-3">
        <h2 class="mb-0 main-color-green-text">最新健康文章</h2>
        <router-link :to="{ name: 'cnt-articles' }" class="btn teal-reflect-button ms-auto">查看全部 →</router-link>
      </div>
      <p v-if="errorMessage" class="text-center py-5">
        <span class="text-danger d-block mb-3">{{ errorMessage }}</span>
        <button type="button" class="btn main-color-green" @click="load">重新載入</button>
      </p>
      <p v-else-if="!articles" class="text-center text-muted py-5">文章載入中…</p>
      <p v-else-if="!articles.length" class="text-center text-muted py-5">目前還沒有文章</p>
      <div v-else class="row g-4">
        <div v-for="(article, index) in articles" :key="article.pageId" class="col-12 col-md-6 col-xl-4">
          <ArticleCard :article="article" :cover="covers[index]" />
        </div>
      </div>
    </section>

    <section class="pb-5">
      <h2 class="main-color-green-text">營養分析</h2>
      <p class="text-muted">查詢一種食材的營養成分，或一次比較 2 到 6 種食材，用長條圖、雷達圖等圖表看出差異。</p>
      <div class="d-flex flex-column flex-sm-row gap-3">
        <router-link :to="{ name: 'cnt-nutrition' }" class="btn teal-reflect-button">單項食材分析 →</router-link>
        <router-link :to="{ name: 'cnt-nutrition-compare' }" class="btn teal-reflect-button">多項食材比較 →</router-link>
      </div>
    </section>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { errorText } from '@/api/http'
import { getLatestArticles } from '@/api/modules/cnt/articles'
import ArticleCard from '@/components/modules/cnt/ArticleCard.vue'
import { randomCovers } from '@/utils/articleCovers'

const LATEST_COUNT = 3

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
.hero {
  background:
    radial-gradient(60% 60% at 50% 40%, rgba(255, 255, 255, 0.18) 0%, rgba(255, 255, 255, 0) 60%),
    linear-gradient(160deg, var(--main-color) 0%, rgb(38, 150, 140) 60%, rgb(120, 180, 120) 100%);
}
.hero-text {
  max-width: 680px;
}
</style>
