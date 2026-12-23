<template>
  <section class="py-5">
    <div class="container">
      <h2 class="text-center mb-5">商品分類</h2>
      <div class="row g-3 g-md-4">
        <div v-for="category in CATEGORIES" :key="category.productTypeId" class="col-6 col-lg-3">
          <router-link :to="categoryLink(category.slug, category.productTypeId)" class="category">
            <img :src="category.icon" alt="" width="72" height="72" />
            <span>{{ category.name }}</span>
          </router-link>
        </div>
      </div>
    </div>
  </section>
</template>

<script setup>
import { CATEGORIES, categoryLink } from '@/constants/navigation'
</script>

<style scoped>
.category {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
  align-items: center;
  height: 100%;
  padding: 1.5rem 1rem;
  font-size: 1.15rem;
  font-weight: 600;
  color: #212529;
  text-decoration: none;
  background: #fff;
  border-radius: 1rem;
  box-shadow: 0 5px 15px rgba(0, 0, 0, 0.08);
  transition: all 0.3s ease;
}
.category:hover {
  color: #007083;
  box-shadow: 0 10px 25px rgba(0, 0, 0, 0.15);
  transform: translateY(-5px);
}
.category img {
  object-fit: contain;
}
</style>
