<!-- 我買過的文章 -->
<template>
  <div>
    <div class="d-flex flex-wrap align-items-center gap-3 mb-4">
      <h1 class="h2 mb-0 main-color-green-text">我買過的文章</h1>
      <router-link :to="{ name: 'cnt-articles' }" class="btn btn-sm btn-outline-primary rounded-pill ms-md-auto">← 返回文章列表</router-link>
    </div>

    <div v-if="errorText" class="text-center py-5">
      <p class="text-danger">{{ errorText }}</p>
      <button type="button" class="btn btn-primary" @click="load(paged.page)">重新載入</button>
    </div>
    <div v-else-if="paged.items.length" class="row g-3" data-paged-list :class="{ 'opacity-50': loading }">
      <div v-for="article in paged.items" :key="article.purchaseId" class="col-12 col-xl-6">
        <div class="card h-100 shadow-sm">
          <div class="card-body d-flex flex-column">
            <div class="d-flex flex-wrap justify-content-between gap-2 mb-2">
              <span class="badge bg-light main-color-green-text border">{{ article.categoryName }}</span>
              <small class="text-muted">購買日期：{{ formatDate(article.purchasedDate) }}</small>
            </div>
            <h2 class="h5 main-color-green-text">{{ article.title }}</h2>
            <p>售價：<strong class="text-danger">{{ formatPrice(article.unitPrice) }}</strong></p>
            <div class="d-flex align-items-center justify-content-end gap-2 mt-auto">
              <template v-if="article.isAvailable">
                <small v-if="article.isArchived" class="text-muted">已下架，您可以繼續看</small>
                <router-link :to="{ name: 'cnt-article-detail', params: { id: article.pageId } }" class="btn btn-sm btn-primary">前往閱讀 →</router-link>
              </template>
              <span v-else class="text-muted">這篇文章目前不能閱讀</span>
            </div>
          </div>
        </div>
      </div>
    </div>
    <div v-else class="text-center text-muted py-5">
      <template v-if="loading">載入中…</template>
      <template v-else>
        <p>目前還沒有購買紀錄</p>
        <router-link :to="{ name: 'cnt-articles' }" class="btn btn-primary px-4">去逛逛文章 →</router-link>
      </template>
    </div>
    <PagerBar v-if="!errorText" :page="paged.page" :page-size="paged.pageSize" :total="paged.total" :disabled="loading" @change="load" />
  </div>
</template>

<script setup>
import PagerBar from '@/components/ui/PagerBar.vue'
import { usePagedList } from '@/composables/usePagedList'
import { formatDate } from '@/utils/dateFormat'
import { formatPrice } from '@/utils/productUtils'

const { paged, loading, errorText, load } = usePagedList('/cnt/purchases', () => ({ pageSize: 12 }), '購買紀錄讀取失敗')
load()
</script>
