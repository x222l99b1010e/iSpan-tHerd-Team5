<template>
  <AccountLayout title="我的收藏">
    <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-3">
      <h2 class="h4 fw-bold mb-0">已收藏的商品</h2>
      <form class="input-group search" role="search" @submit.prevent="go({ q: keyword })">
        <input v-model.trim="keyword" type="search" class="form-control" placeholder="商品名稱" aria-label="搜尋收藏的商品" maxlength="100" />
        <button class="btn btn-primary" aria-label="搜尋"><i class="bi bi-search"></i></button>
      </form>
    </div>

    <div v-if="errorText" class="alert alert-danger d-flex justify-content-between align-items-center" role="alert">
      {{ errorText }}
      <button type="button" class="btn btn-sm btn-outline-danger" @click="reload">再試一次</button>
    </div>
    <p v-else-if="!paged.items.length" class="text-center text-muted py-5">
      <template v-if="loading">載入中…</template>
      <template v-else-if="searched">沒有名稱包含「{{ searched }}」的收藏</template>
      <template v-else>還沒有收藏商品。在商品頁按愛心，就會列在這裡。</template>
    </p>

    <ul v-else class="list-group" data-paged-list :class="{ 'opacity-50': loading }">
      <li v-for="item in paged.items" :key="item.productId" class="list-group-item item">
        <img :src="productImage(item.imageUrl)" alt="" loading="lazy" @error="useDefaultImage" />
        <div class="flex-grow-1">
          <router-link v-if="item.isPublished" :to="{ name: 'product-detail', params: { id: item.productId } }" class="name line-clamp-2">{{ item.productName }}</router-link>
          <span v-else class="name line-clamp-2">{{ item.productName }}</span>
          <div class="small text-muted">
            {{ formatDate(item.favoritedDate) }} 收藏
            <ProductBadge v-if="item.badgeName && item.isPublished" class="ms-2" :badge="item.badge" :name="item.badgeName" />
          </div>
          <BrandPriceNote v-if="item.isPublished" :rate="item.brandDiscountRate" :price="item.discountedPrice" />
        </div>
        <div class="text-end text-nowrap">
          <strong v-if="item.isPublished" class="d-block mb-1">{{ formatPrice(item.billingPrice) }}</strong>
          <span v-if="!item.isPublished || item.isSoldOut" class="badge text-bg-secondary d-block mb-2">{{ item.isPublished ? '已售完' : '已下架' }}</span>
          <button type="button" class="btn btn-sm btn-outline-danger" :disabled="removing === item.productId" @click="remove(item)">移除</button>
        </div>
      </li>
    </ul>
    <PagerBar :page="paged.page" :page-size="paged.pageSize" :total="paged.total" :disabled="loading" @change="go({ page: $event })" />
  </AccountLayout>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { errorText as messageOf } from '@/api/http'
import { setFavorite } from '@/api/modules/prod/products'
import AccountLayout from '@/components/account/AccountLayout.vue'
import ProductBadge from '@/components/modules/prod/card/ProductBadge.vue'
import BrandPriceNote from '@/components/modules/prod/common/BrandPriceNote.vue'
import PagerBar from '@/components/ui/PagerBar.vue'
import { useRoutedList } from '@/composables/useRoutedList'
import { formatDate } from '@/utils/dateFormat'
import { formatPrice, productImage, useDefaultImage } from '@/utils/productUtils'
import { confirm, errorToast, toast } from '@/utils/sweetalert'

const route = useRoute()
/** 目前清單用的關鍵字；輸入到一半還沒按搜尋時和 keyword 不同 */
const searched = computed(() => String(route.query.q ?? ''))
const keyword = ref('')
watch(searched, (text) => (keyword.value = text), { immediate: true })
const { paged, loading, errorText, reload, go } = useRoutedList('/user/favorites', () => ({ keyword: searched.value || undefined }), '收藏讀取失敗')

const removing = ref(0)
async function remove(item) {
  if (!(await confirm(item.productName, '從收藏移除？', { confirmText: '移除', danger: true }))) return
  removing.value = item.productId
  try {
    await setFavorite(item.productId, false)
    toast('已移除')
    await reload()
  } catch (err) {
    errorToast(messageOf(err, '移除失敗，請稍後再試'))
  } finally {
    removing.value = 0
  }
}
</script>

<style scoped>
.search {
  width: min(20rem, 100%);
}
.item {
  display: flex;
  gap: 1rem;
  align-items: center;
}
.item img {
  flex-shrink: 0;
  width: 72px;
  height: 72px;
  object-fit: contain;
}
.name {
  font-weight: 500;
  color: var(--bs-body-color);
  text-decoration: none;
}
a.name:hover {
  color: var(--main-color);
  text-decoration: underline;
}
</style>
