<!-- 首頁的暢銷商品，只放前幾名 -->
<template>
  <section class="py-5">
    <div class="container">
      <SectionHeading title="暢銷排行">
        <router-link :to="{ name: 'product-hot-rank' }" class="btn btn-sm btn-outline-primary">查看全部</router-link>
      </SectionHeading>
      <ProductList :products="products" :loading="loading" :error-text="failText" empty-text="目前沒有暢銷商品" @retry="load" />
    </div>
  </section>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import { errorText } from '@/api/http'
import { searchProducts } from '@/api/modules/prod/products'
import ProductList from '@/components/modules/prod/list/ProductList.vue'
import SectionHeading from '@/components/ui/SectionHeading.vue'

const COUNT = 4

const products = ref([])
const loading = ref(false)
const failText = ref('')

async function load() {
  loading.value = true
  failText.value = ''
  try {
    products.value = (await searchProducts({ hot: true, pageSize: COUNT })).items
  } catch (err) {
    failText.value = errorText(err, '讀不到暢銷商品，請稍後再試')
  } finally {
    loading.value = false
  }
}
onMounted(load)
</script>
