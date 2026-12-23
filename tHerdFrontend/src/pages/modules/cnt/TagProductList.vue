<!-- 文章標籤的相關商品，頁碼與排序放在網址上 -->
<template>
  <div>
    <h1 class="h2 fw-bold text-center main-color-green-text">相關商品</h1>
    <p v-if="tag" class="text-center text-muted">標籤 <span class="badge rounded-pill main-color-green">#{{ tag.tagName }}</span></p>
    <div v-if="tagError" class="text-center py-5">
      <p>{{ tagError }}</p>
      <router-link :to="{ name: 'cnt-articles' }" class="btn main-color-green">看健康文章</router-link>
    </div>

    <template v-else>
      <div class="d-flex flex-wrap justify-content-between align-items-center gap-2">
        <span class="text-muted">共 {{ paged.total }} 件商品</span>
        <label class="d-flex align-items-center gap-2">
          <span class="text-muted text-nowrap">排序</span>
          <select class="form-select form-select-sm" :value="sort" @change="go({ sort: $event.target.value })">
            <option v-for="(option, key) in SORTS" :key="key" :value="key">{{ option.text }}</option>
          </select>
        </label>
      </div>
      <ProductList
        :products="paged.items"
        :total="paged.total"
        :page="paged.page"
        :page-size="paged.pageSize"
        :loading="loading"
        :error-text="errorText"
        empty-text="這個標籤目前沒有商品"
        @page-change="go({ sort, page: $event })"
        @retry="load(page)"
      />
    </template>
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { http, errorText as messageOf } from '@/api/http'
import ProductList from '@/components/modules/prod/list/ProductList.vue'
import { usePagedList } from '@/composables/usePagedList'
import { usePageTitle } from '@/composables/usePageTitle'

const SORTS = {
  default: { text: '預設' },
  'price-asc': { text: '價格低到高', sortBy: 'price', sortDesc: false },
  'price-desc': { text: '價格高到低', sortBy: 'price', sortDesc: true },
}

const props = defineProps({ tagId: { type: Number, required: true } })
const route = useRoute()
const router = useRouter()

const page = computed(() => Number(route.query.page) || 1)
const sort = computed(() => (Object.hasOwn(SORTS, route.query.sort ?? '') ? route.query.sort : 'default'))
const go = (query) => router.push({ query })

const { paged, loading, errorText, load } = usePagedList(
  () => `/cnt/tags/${props.tagId}/products`,
  () => ({ pageSize: 24, sortBy: SORTS[sort.value].sortBy, sortDesc: SORTS[sort.value].sortDesc }),
  '商品讀取失敗',
)
watch([() => props.tagId, page, sort], () => load(page.value), { immediate: true })

const tag = ref(null)
const tagError = ref('')
watch(
  () => props.tagId,
  async (id) => {
    tag.value = null
    tagError.value = ''
    try {
      const { data } = await http.get(`/cnt/tags/${id}`)
      if (id === props.tagId) tag.value = data.data
    } catch (error) {
      if (id === props.tagId) tagError.value = messageOf(error, '標籤讀取失敗，請稍後再試')
    }
  },
  { immediate: true },
)
usePageTitle(() => tag.value && `${tag.value.tagName}相關商品`)
</script>
