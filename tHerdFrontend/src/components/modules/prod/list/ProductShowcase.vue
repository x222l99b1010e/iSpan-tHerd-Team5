<!-- 首頁的熱銷商品，只放前幾名 -->
<template>
  <section class="py-5 bg-light">
    <div class="container">
      <SectionHeading :title="title">
        <router-link :to="{ name: 'product-hot-rank' }" class="btn btn-sm btn-outline-primary">查看全部</router-link>
      </SectionHeading>
      <ProductList :products="products" :loading="loading" :error-text="failText" empty-text="目前沒有熱銷商品" @retry="load" />
    </div>
  </section>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import { errorText } from '@/api/http'
import { searchProducts } from '@/api/modules/prod/products'
import ProductList from '@/components/modules/prod/list/ProductList.vue'
import SectionHeading from '@/components/ui/SectionHeading.vue'

const props = defineProps({
  title: { type: String, default: '熱銷產品' },
  count: { type: Number, default: 4 },
})

const products = ref([])
const loading = ref(false)
const failText = ref('')

async function load() {
  loading.value = true
  failText.value = ''
  try {
    products.value = (await searchProducts({ hot: true, pageSize: props.count })).items
  } catch (err) {
    failText.value = errorText(err, '讀不到熱銷商品，請稍後再試')
  } finally {
    loading.value = false
  }
}
onMounted(load)
</script>
