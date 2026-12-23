<!-- 商品卡片清單與分頁。查詢由外層負責，換頁時觸發 page-change；換頁後路由會捲回 data-paged-list 的開頭 -->
<template>
  <section class="py-4" data-paged-list>
    <div v-if="errorText" class="text-center py-5">
      <p class="text-danger mb-3">{{ errorText }}</p>
      <button type="button" class="btn main-color-green" @click="$emit('retry')">重新載入</button>
    </div>
    <div v-else-if="products.length" class="row g-3 g-md-4" :class="{ 'opacity-50': loading }">
      <div v-for="product in products" :key="product.productId" class="col-6 col-md-4 col-xl-3 d-flex justify-content-center">
        <ProductCard :product="product" />
      </div>
    </div>
    <div v-else class="text-center text-muted py-5 fs-5">{{ loading ? '載入中…' : emptyText }}</div>

    <nav v-if="!errorText && totalPages > 1" class="mt-5" aria-label="分頁">
      <ul class="pagination justify-content-center flex-wrap mb-0">
        <li v-for="button in pageButtons" :key="button.text" class="page-item" :class="{ disabled: button.disabled, active: button.active }">
          <button type="button" class="page-link" :disabled="button.disabled" :aria-current="button.active ? 'page' : null" @click="go(button.page)">
            {{ button.text }}
          </button>
        </li>
      </ul>
      <form class="d-flex justify-content-center align-items-center gap-2 mt-3" @submit.prevent="jump">
        <label :for="jumpId" class="text-muted">跳至第</label>
        <input :id="jumpId" v-model.number="jumpTo" type="number" class="form-control form-control-sm jump-input" min="1" :max="totalPages" required />
        <span class="text-muted">/ {{ totalPages }} 頁</span>
        <button class="btn btn-sm main-color-green">前往</button>
      </form>
    </nav>
  </section>
</template>

<script setup>
import { computed, ref, useId } from 'vue'
import ProductCard from '@/components/modules/prod/card/ProductCard.vue'

const props = defineProps({
  products: { type: Array, required: true },
  total: { type: Number, default: 0 },
  page: { type: Number, default: 1 },
  pageSize: { type: Number, default: 40 },
  loading: { type: Boolean, default: false },
  errorText: { type: String, default: '' },
  emptyText: { type: String, default: '查無相關商品' },
})
const emit = defineEmits(['page-change', 'retry'])

/** 一次列出幾個頁碼 */
const VISIBLE_PAGES = 5

const totalPages = computed(() => Math.ceil(props.total / props.pageSize))
const pageButtons = computed(() => {
  const { page } = props
  const last = totalPages.value
  const start = Math.max(1, Math.min(page - Math.floor(VISIBLE_PAGES / 2), last - VISIBLE_PAGES + 1))
  const numbers = Array.from({ length: Math.min(VISIBLE_PAGES, last) }, (_, i) => start + i)
  return [
    { text: '第一頁', page: 1, disabled: page <= 1 },
    { text: '上一頁', page: page - 1, disabled: page <= 1 },
    ...numbers.map((number) => ({ text: String(number), page: number, active: number === page })),
    { text: '下一頁', page: page + 1, disabled: page >= last },
    { text: '最後一頁', page: last, disabled: page >= last },
  ]
})

const jumpId = useId()
const jumpTo = ref()
function jump() {
  go(jumpTo.value)
  jumpTo.value = undefined
}

function go(page) {
  if (page !== props.page) emit('page-change', page)
}
</script>

<style scoped>
.page-link {
  color: rgb(0, 112, 131);
  font-weight: 500;
  padding: 0.4rem 0.75rem;
}
.page-link:hover {
  background-color: rgb(77, 180, 193);
  color: #212529;
}
.page-item.disabled .page-link {
  color: #767676;
  background-color: #f8f9fa;
}
.page-item.active .page-link {
  background-color: rgb(0, 112, 131);
  border-color: rgb(0, 112, 131);
  color: #fff;
}
.jump-input {
  width: 80px;
}
</style>
