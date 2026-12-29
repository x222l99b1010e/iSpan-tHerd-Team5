import { computed, ref } from 'vue'
import { getArticleCategories } from '@/api/modules/cnt/articles'

const categories = ref([])
const failed = ref(false)
let loading = null

/** 健康文章的分類與篇數，側邊選單和文章清單共用，只讀一次；讀失敗時可以再試 */
export function useArticleCategories() {
  const load = () =>
    (loading ??= getArticleCategories().then(
      (list) => {
        categories.value = list
        failed.value = false
      },
      () => {
        failed.value = true
        loading = null
      },
    ))
  load()

  /** 還沒讀到時是 null */
  const total = computed(() => (categories.value.length ? categories.value.reduce((sum, category) => sum + category.articleCount, 0) : null))
  return { categories, total, failed, load }
}
