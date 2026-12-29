<!-- 健康文章 -->
<template>
  <div class="article-page mx-auto">
    <PaymentNotice :key="id" />
    <div class="d-flex flex-wrap align-items-center gap-2 mb-3">
      <button type="button" class="btn btn-sm btn-primary" @click="backToList">← 返回文章列表</button>
      <router-link v-if="auth.isAuthenticated" :to="{ name: 'cnt-my-articles' }" class="btn btn-sm btn-primary">我買過的文章 →</router-link>
      <div v-if="article && !article.isArchived" class="d-flex align-items-center gap-2 ms-auto">
        <span class="text-muted small d-none d-sm-inline">分享：</span>
        <ShareLinks class="share-row" :path="router.resolve({ name: 'cnt-article-detail', params: { id } }).href" />
      </div>
    </div>

    <div v-if="errorMessage" class="text-center py-5">
      <p class="fs-5">{{ errorMessage }}</p>
      <button v-if="canRetry" type="button" class="btn btn-primary" @click="load">重新載入</button>
    </div>
    <p v-else-if="!article" class="text-center text-muted py-5">文章載入中…</p>

    <article v-else>
      <p v-if="article.isArchived" class="alert alert-secondary">這篇文章已經下架，不再公開。您買過這篇文章，可以繼續看。</p>
      <div class="panel p-4 p-lg-5">
        <header class="border-bottom pb-3 mb-4">
          <h1 class="h2 page-title">{{ article.title }}</h1>
          <p class="text-muted mb-0">{{ article.categoryName }}　{{ formatDate(article.publishedDate) }}</p>
        </header>

        <ArticlePaywall v-if="!article.canView" :article="article" class="my-4" @purchased="load" />

        <template v-else>
          <ArticleToc v-if="content.headings.length > 1" :headings="content.headings" />

          <!-- 圖片放在別的網站，失效時不留下破圖 -->
          <div class="article-content" @error.capture="hideBrokenImage">
            <div v-for="(block, index) in content.blocks" :key="index" class="mb-4">
              <div v-if="block.type === 'richtext'" v-html="block.html"></div>
              <img v-else-if="block.type === 'image'" :src="block.url" :alt="block.alt" class="img-fluid rounded" loading="lazy" />
              <ArticleCta v-else-if="block.type === 'cta'" :link="block.link" />
            </div>
          </div>
        </template>

        <section v-if="article.tags.length" class="mt-5 pt-4 border-top">
          <h2 class="h4 main-color-green-text">相關標籤</h2>
          <div class="d-flex flex-wrap gap-2">
            <template v-for="tag in article.tags" :key="tag.tagId">
              <router-link v-if="tag.hasProducts" :to="{ name: 'cnt-tag-products', params: { tagId: tag.tagId } }" class="tag main-color-green-text">
                # {{ tag.tagName }}
              </router-link>
              <span v-else class="tag"># {{ tag.tagName }}</span>
            </template>
          </div>
        </section>
      </div>

      <section v-if="article.recommended.length" class="mt-5">
        <SectionHeading title="你可能還想看" />
        <div class="row g-3">
          <div v-for="other in article.recommended" :key="other.pageId" class="col-12 col-md-6 col-xl-4">
            <ArticleCard :article="other" />
          </div>
        </div>
      </section>
    </article>
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { errorText } from '@/api/http'
import { getArticle } from '@/api/modules/cnt/articles'
import ArticleCard from '@/components/modules/cnt/ArticleCard.vue'
import ArticleCta from '@/components/modules/cnt/ArticleCta.vue'
import ArticlePaywall from '@/components/modules/cnt/ArticlePaywall.vue'
import ArticleToc from '@/components/modules/cnt/ArticleToc.vue'
import PaymentNotice from '@/components/modules/cnt/PaymentNotice.vue'
import SectionHeading from '@/components/ui/SectionHeading.vue'
import ShareLinks from '@/components/ui/ShareLinks.vue'
import { useBackToList } from '@/composables/useBackToList'
import { usePageTitle } from '@/composables/usePageTitle'
import { useAuthStore } from '@/stores/auth'
import { parseArticle } from '@/utils/articleContent'
import { formatDate } from '@/utils/dateFormat'

const props = defineProps({ id: { type: Number, required: true } })
const auth = useAuthStore()
const router = useRouter()

const article = ref(null)
const errorMessage = ref('')
const canRetry = ref(false)
const content = computed(() => parseArticle(article.value.blocks))
usePageTitle(() => article.value?.title)

async function load() {
  const { id } = props
  errorMessage.value = ''
  try {
    const found = await getArticle(id)
    if (id === props.id) article.value = found
  } catch (error) {
    if (id !== props.id) return
    errorMessage.value = errorText(error, '文章讀取失敗，請稍後再試')
    canRetry.value = error.response?.status !== 404
  }
}
watch(
  () => props.id,
  () => {
    article.value = null
    load()
  },
  { immediate: true },
)
// 登入或登出後，能不能看全文會不一樣
watch(() => auth.isAuthenticated, load)

const backToList = useBackToList('cnt-articles')

function hideBrokenImage({ target }) {
  if (target.tagName === 'IMG') target.style.display = 'none'
}
</script>

<style scoped>
.article-page {
  max-width: 960px;
}
@media (max-width: 575.98px) {
  .share-row {
    --share-columns: 5;
  }
}
.article-content {
  line-height: 1.85;
  overflow-wrap: anywhere;
}
.article-content :deep(:is(h2, h3)) {
  margin: 1.5rem 0 1rem;
  /* 上方固定著文章目錄 */
  scroll-margin-top: 60px;
  color: var(--main-color);
}
.article-content :deep(img) {
  max-width: 100%;
  height: auto;
}
.article-content :deep(iframe),
.article-content :deep(table) {
  max-width: 100%;
}
.article-content :deep(.table thead th) {
  color: var(--title-color);
  background: #d2ecef;
}
/* 英文單字不要從中間斷開，標題列與第一欄的中文也不要 */
.article-content :deep(.table td) {
  overflow-wrap: break-word;
}
.article-content :deep(.table :is(th, td:first-child)) {
  overflow-wrap: normal;
  word-break: keep-all;
}
/* 欄位多的表格在小螢幕左右捲動 */
@media (max-width: 767.98px) {
  .article-content :deep(.table:has(th:nth-child(3))) {
    display: block;
    overflow-x: auto;
  }
  .article-content :deep(.table:has(th:nth-child(3)) td:last-child) {
    min-width: 7.5rem;
  }
  .article-content :deep(.table:has(th:nth-child(4)) td:not(:first-child)) {
    min-width: 8.5rem;
  }
}
.tag {
  padding: 0.35rem 0.6rem;
  font-size: 0.95rem;
  text-decoration: none;
  background-color: #d1f0e5;
  border-radius: var(--radius-sm);
}
a.tag:hover {
  background-color: #c6ecdf;
  text-decoration: underline;
}
span.tag {
  background-color: #eef1f0;
}
</style>
