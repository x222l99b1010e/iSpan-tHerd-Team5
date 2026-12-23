import { computed, ref } from 'vue'
import { getArticleCategories } from '@/api/modules/cnt/articles'

const categories = ref([])
let loading = null

/** 健康文章的分類與篇數，側邊選單和文章清單共用，只讀一次；讀失敗時下次再試 */
export function useArticleCategories() {
  loading ??= getArticleCategories()
    .then((list) => (categories.value = list))
    .catch(() => (loading = null))

  const total = computed(() => categories.value.reduce((sum, category) => sum + category.articleCount, 0))
  return { categories, total }
}
