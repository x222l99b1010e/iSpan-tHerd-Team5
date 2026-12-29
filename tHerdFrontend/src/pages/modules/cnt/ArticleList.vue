<!-- 健康文章清單。分類、關鍵字與頁碼都放在網址上 -->
<template>
  <div>
    <PaymentNotice />
    <div class="d-flex flex-column flex-xl-row align-items-xl-center gap-3 mb-4">
      <div class="d-flex align-items-center flex-wrap gap-3">
        <h1 class="h2 mb-0 page-title">健康文章</h1>
        <router-link v-if="auth.isAuthenticated" :to="{ name: 'cnt-my-articles' }" class="btn btn-sm btn-primary">我買過的文章 →</router-link>
      </div>
      <form class="input-group search ms-xl-auto" role="search" @submit.prevent="go({ keyword: input.trim() })">
        <input v-model="input" type="search" class="form-control" placeholder="搜尋文章標題" aria-label="搜尋文章標題" maxlength="100" />
        <button class="btn btn-primary">搜尋</button>
        <button v-if="keyword || categoryId" type="button" class="btn btn-outline-secondary" @click="go({ keyword: '', categoryId: null })">清除篩選</button>
      </form>
    </div>

    <div class="d-flex flex-wrap gap-2 mb-4">
      <button
        v-for="tab in tabs"
        :key="tab.id"
        type="button"
        class="btn"
        :class="tab.id === categoryId ? 'btn-primary' : 'btn-outline-primary'"
        :aria-pressed="tab.id === categoryId"
        @click="go({ categoryId: tab.id })"
      >
        {{ tab.name }}<template v-if="tab.articleCount !== null"> ({{ tab.articleCount }})</template>
      </button>
      <span v-if="failed" class="d-flex align-items-center gap-2 text-danger">
        分類讀取失敗
        <button type="button" class="btn btn-sm btn-primary" @click="loadCategories">再試一次</button>
      </span>
    </div>

    <div data-paged-list>
      <div v-if="errorText" class="text-center py-5">
        <p class="text-danger">{{ errorText }}</p>
        <button type="button" class="btn btn-primary" @click="load(page)">重新載入</button>
      </div>
      <div v-else-if="paged.items.length" class="row g-4" :class="{ 'opacity-50': loading }">
        <div v-for="article in paged.items" :key="article.pageId" class="col-12 col-md-6 col-xl-4">
          <ArticleCard :article="article" />
        </div>
      </div>
      <p v-else class="text-center text-muted py-5">{{ loading ? '載入中…' : '找不到符合的文章，試試其他關鍵字或分類' }}</p>
    </div>
    <PagerBar v-if="!errorText" :page="paged.page" :page-size="paged.pageSize" :total="paged.total" :disabled="loading" @change="go({ page: $event })" />
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import ArticleCard from '@/components/modules/cnt/ArticleCard.vue'
import PaymentNotice from '@/components/modules/cnt/PaymentNotice.vue'
import PagerBar from '@/components/ui/PagerBar.vue'
import { useArticleCategories } from '@/composables/modules/cnt/useArticleCategories'
import { usePagedList } from '@/composables/usePagedList'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()

const { categories, total, failed, load: loadCategories } = useArticleCategories()
const tabs = computed(() => [{ id: null, name: '全部', articleCount: total.value }, ...categories.value])

const categoryId = computed(() => Number(route.query.categoryId) || null)
const keyword = computed(() => String(route.query.q ?? ''))
const page = computed(() => Number(route.query.page) || 1)

/** 換分類或關鍵字時從第一頁開始 */
function go(changes) {
  const next = { categoryId: categoryId.value, keyword: keyword.value, page: 1, ...changes }
  router.push({
    query: { categoryId: next.categoryId ?? undefined, q: next.keyword || undefined, page: next.page > 1 ? next.page : undefined },
  })
}

const input = ref('')
watch(keyword, (text) => (input.value = text), { immediate: true })

const { paged, loading, errorText, load } = usePagedList(
  '/cnt/articles',
  () => ({ pageSize: 12, categoryId: categoryId.value ?? undefined, keyword: keyword.value || undefined }),
  '文章讀取失敗',
)
watch([categoryId, keyword, page], () => load(page.value), { immediate: true })
</script>

<style scoped>
.search {
  max-width: 480px;
}
</style>
