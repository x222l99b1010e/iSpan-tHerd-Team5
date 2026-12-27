<template>
  <section class="py-5">
    <div class="container">
      <SectionHeading title="商品分類" />
      <div class="panel cells">
        <router-link v-for="category in CATEGORIES" :key="category.productTypeId" :to="categoryLink(category.slug, category.productTypeId)" class="category">
          <img :src="category.icon" alt="" width="52" height="52" />
          <span>{{ category.name }}</span>
          <i class="bi bi-chevron-right ms-auto"></i>
        </router-link>
      </div>
    </div>
  </section>
</template>

<script setup>
import SectionHeading from '@/components/ui/SectionHeading.vue'
import { CATEGORIES, categoryLink } from '@/constants/navigation'
</script>

<style scoped>
/* 一塊面板切成八格，格線是底色露出來的 */
.cells {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 1px;
  overflow: hidden;
  background: var(--hair);
}
.category {
  display: flex;
  gap: 1rem;
  align-items: center;
  padding: 1.4rem 1.5rem;
  font-size: 1.15rem;
  font-weight: 600;
  color: var(--title-color);
  text-decoration: none;
  background: var(--cell-gradient);
}
.category img {
  object-fit: contain;
}
.category .bi {
  font-size: 1rem;
  color: var(--field-line);
  transition: transform 0.2s ease;
}
.category:hover,
.category:focus-visible {
  color: var(--main-color);
  background: linear-gradient(145deg, #f1fafb, #cdebef);
  box-shadow: inset 0 -3px 0 var(--main-color);
}
.category:focus-visible {
  outline-offset: -3px;
}
.category:hover .bi {
  color: var(--main-color);
  transform: translateX(4px);
}

@media (max-width: 991.98px) {
  .cells {
    grid-template-columns: 1fr 1fr;
  }
  .category {
    gap: 0.6rem;
    padding: 1rem 0.75rem;
    font-size: 1rem;
  }
  .category img {
    width: 36px;
    height: 36px;
  }
}
</style>
