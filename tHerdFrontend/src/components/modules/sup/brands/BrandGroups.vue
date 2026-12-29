<!-- 品牌 A–Z 清單，可以只看收藏的 -->
<template>
  <section>
    <div class="btn-group mb-4" role="group" aria-label="要看哪些品牌">
      <template v-for="option in OPTIONS" :key="option.text">
        <input :id="`brand-filter-${option.onlyFavorites}`" v-model="onlyFavorites" type="radio" class="btn-check" name="brand-filter" :value="option.onlyFavorites" />
        <label class="btn btn-outline-primary" :for="`brand-filter-${option.onlyFavorites}`">{{ option.text }}</label>
      </template>
    </div>

    <div v-if="onlyFavorites && !shown.length" class="text-center text-muted fs-5 py-5">
      <p>{{ emptyText }}</p>
      <button v-if="state === 'failed'" type="button" class="btn btn-primary" @click="load">重新載入</button>
    </div>
    <div v-for="group in shown" :id="letterId(group.letter)" :key="group.letter" class="group">
      <h2 class="letter">{{ group.letter }}</h2>
      <ul class="brand-list list-unstyled mb-0">
        <li v-for="brand in group.brands" :key="brand.brandId" class="brand">
          <BrandFavoriteButton :on="ids.has(brand.brandId)" :brand-name="brand.brandName" @click="toggle(brand.brandId)" />
          <router-link :to="toBrandSlug(brand.brandName, brand.brandId)" class="brand-name">{{ brand.brandName }}</router-link>
          <span v-if="brand.discountRate" class="discount">{{ foldText(brand.discountRate) }}</span>
        </li>
      </ul>
    </div>
  </section>
</template>

<script setup>
import { computed, ref } from 'vue'
import BrandFavoriteButton from '@/components/modules/sup/brands/BrandFavoriteButton.vue'
import { useFavoriteBrands } from '@/composables/modules/sup/useFavoriteBrands'
import { useAuthStore } from '@/stores/auth'
import { foldText } from '@/utils/productUtils'
import { letterId, toBrandSlug } from '@/utils/supSlugify'

const props = defineProps({
  groups: { type: Array, required: true },
})

const OPTIONS = [
  { onlyFavorites: false, text: '所有品牌' },
  { onlyFavorites: true, text: '已收藏品牌' },
]

const auth = useAuthStore()
const { ids, state, load, toggle } = useFavoriteBrands()
const onlyFavorites = ref(false)
const emptyText = computed(() => {
  if (!auth.isAuthenticated) return '登入後才看得到收藏的品牌'
  return { loading: '載入中…', failed: '收藏的品牌讀取失敗，請再試一次' }[state.value] ?? '目前沒有收藏的品牌'
})
const shown = computed(() =>
  onlyFavorites.value
    ? props.groups.map((group) => ({ ...group, brands: group.brands.filter((brand) => ids.value.has(brand.brandId)) })).filter((group) => group.brands.length)
    : props.groups,
)
</script>

<style scoped>
/* 跳到某個字母時，標題不要被固定在頁首下方的字母列蓋住 */
.group {
  margin-bottom: 24px;
  scroll-margin-top: 58px;
}
.letter {
  padding-bottom: 6px;
  font-size: 1.25rem;
  font-weight: 700;
  border-bottom: 1px solid var(--hair);
}
.brand-list {
  columns: 220px;
  column-gap: 16px;
}
.brand {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 6px 0;
  break-inside: avoid;
}
.brand-name {
  font-size: 1.1rem;
  font-weight: 700;
  color: var(--main-color);
  text-decoration: none;
}
.brand-name:hover {
  text-decoration: underline;
}
.discount {
  padding: 2px 6px;
  font-size: 0.75rem;
  font-weight: 700;
  color: var(--main-color);
  white-space: nowrap;
  background: rgba(0, 147, 171, 0.1);
  border: 1px solid var(--main-color);
  border-radius: var(--radius-sm);
}
</style>
