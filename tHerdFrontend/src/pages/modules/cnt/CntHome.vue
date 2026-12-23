<!-- 健康中心首頁 -->
<template>
  <div>
    <section class="hero rounded-3 text-white px-4 px-lg-5">
      <h1 class="display-5 fw-bold">健康中心</h1>
      <p class="lead fw-bold mb-3">探索健康知識，認識食材營養</p>
      <p class="hero-text mb-0">閱讀健康文章，也可以查詢食材的營養成分，用圖表比較不同食材的差異。</p>
    </section>

    <section class="py-5">
      <div class="d-flex align-items-center mb-3">
        <h2 class="mb-0 main-color-green-text">最新健康文章</h2>
        <router-link :to="{ name: 'cnt-articles' }" class="btn btn-primary ms-auto">查看全部 →</router-link>
      </div>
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

    <section class="pb-5">
      <h2 class="main-color-green-text">營養分析</h2>
      <div class="row g-4 mt-0">
        <div v-for="tool in NUTRITION_TOOLS" :key="tool.title" class="col-12 col-md-6">
          <router-link :to="tool.to" class="tool h-100 d-flex align-items-center gap-3 p-4 rounded-3 text-decoration-none">
            <span class="tool-icon rounded-circle flex-shrink-0"><i class="bi" :class="tool.icon"></i></span>
            <span class="flex-grow-1">
              <span class="d-block h5 fw-bold mb-1 main-color-green-text">{{ tool.title }}</span>
              <span class="d-block text-muted">{{ tool.text }}</span>
            </span>
            <i class="bi bi-arrow-right fs-4 main-color-green-text"></i>
          </router-link>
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
import { randomCovers } from '@/utils/articleCovers'

const LATEST_COUNT = 3
const NUTRITION_TOOLS = [
  { title: '單項食材分析', text: '查一種食材每 100 公克的營養成分，看看哪些營養素最多。', icon: 'bi-search-heart', to: { name: 'cnt-nutrition' } },
  { title: '多項食材比較', text: '一次比較 2 到 8 種食材，用長條圖、雷達圖等圖表看出差異。', icon: 'bi-bar-chart-line', to: { name: 'cnt-nutrition-compare' } },
]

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
    linear-gradient(90deg, var(--main-color) 40%, rgba(0, 112, 131, 0.4) 72%, rgba(0, 112, 131, 0.2) 100%),
    url('https://images.unsplash.com/photo-1501004318641-b39e6451bec6?q=80&w=1920&auto=format&fit=crop') right 62% / 62% auto no-repeat,
    var(--main-color);
}
.hero-text {
  max-width: 30rem;
  text-wrap: balance;
}
@media (max-width: 767px) {
  .hero {
    background:
      linear-gradient(rgba(0, 112, 131, 0.88), rgba(0, 112, 131, 0.88)),
      url('https://images.unsplash.com/photo-1501004318641-b39e6451bec6?q=80&w=1920&auto=format&fit=crop') center / cover no-repeat;
  }
}
.tool {
  background: #fff;
  border: 1px solid #b0d5d5;
  transition:
    transform 0.25s ease,
    box-shadow 0.25s ease,
    border-color 0.25s ease;
}
.tool:hover {
  border-color: var(--main-color);
  box-shadow: 0 10px 22px rgba(0, 0, 0, 0.1);
  transform: translateY(-4px);
}
.tool-icon {
  display: grid;
  place-items: center;
  width: 56px;
  height: 56px;
  font-size: 1.6rem;
  color: var(--main-color);
  background: #e3f3f3;
}
</style>
