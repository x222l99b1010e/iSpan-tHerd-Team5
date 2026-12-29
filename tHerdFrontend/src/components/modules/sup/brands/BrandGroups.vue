<!-- 品牌 A–Z 清單，可以只看收藏的 -->
<template>
  <section>
    <div class="btn-group mb-4" role="group" aria-label="要看哪些品牌">
      <template v-for="option in OPTIONS" :key="option.text">
        <input :id="`brand-filter-${option.onlyFavorites}`" v-model="onlyFavorites" type="radio" class="btn-check" name="brand-filter" :value="option.onlyFavorites" />
        <label class="btn btn-outline-primary" :for="`brand-filter-${option.onlyFavorites}`">{{ option.text }}</label>
      </template>
    </div>

    <div v-if="onlyFavorites && !groups.length" class="text-center text-muted fs-5 py-5">
      <p>{{ emptyText }}</p>
      <button v-if="favoriteState === 'failed'" type="button" class="btn btn-primary" @click="$emit('reload')">重新載入</button>
    </div>
    <div v-for="group in groups" :id="letterId(group.letter)" :key="group.letter" class="group">
      <h2 class="letter">{{ group.letter }}</h2>
      <ul class="brand-list list-unstyled mb-0">
        <li v-for="brand in group.brands" :key="brand.brandId" class="brand">
          <BrandFavoriteButton :on="favoriteIds.has(brand.brandId)" :brand-name="brand.brandName" @click="$emit('toggle', brand.brandId)" />
          <router-link :to="toBrandSlug(brand.brandName, brand.brandId)" class="brand-name">{{ brand.brandName }}</router-link>
          <span v-if="brand.discountRate" class="discount">{{ foldText(brand.discountRate) }}</span>
        </li>
      </ul>
    </div>
  </section>
</template>

<script setup>
import { computed } from 'vue'
import BrandFavoriteButton from '@/components/modules/sup/brands/BrandFavoriteButton.vue'
import { useAuthStore } from '@/stores/auth'
import { foldText } from '@/utils/productUtils'
import { letterId, toBrandSlug } from '@/utils/supSlugify'

const props = defineProps({
  /** 要列出的品牌，依字母分組 */
  groups: { type: Array, required: true },
  favoriteIds: { type: Set, required: true },
  /** 'loading'、'failed'、'ready' */
  favoriteState: { type: String, required: true },
})
defineEmits(['toggle', 'reload'])
const onlyFavorites = defineModel('onlyFavorites', { type: Boolean, required: true })

const OPTIONS = [
  { onlyFavorites: false, text: '所有品牌' },
  { onlyFavorites: true, text: '已收藏品牌' },
]

const auth = useAuthStore()
const emptyText = computed(() => {
  if (!auth.isAuthenticated) return '登入後才看得到收藏的品牌'
  return { loading: '載入中…', failed: '收藏的品牌讀取失敗，請再試一次' }[props.favoriteState] ?? '目前沒有收藏的品牌'
})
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
  color: #fff;
  white-space: nowrap;
  background: var(--main-color);
  border-radius: var(--radius-sm);
}
</style>
