<!-- 商品圖片：點縮圖切換，點大圖在新分頁開原圖 -->
<template>
  <div class="gallery">
    <component :is="current ? 'a' : 'div'" class="main-image" :href="current?.fileUrl" target="_blank" rel="noopener" :aria-label="current ? '在新分頁開啟原圖' : null">
      <img :src="productImage(current?.fileUrl)" :alt="current?.altText || productName" @error="useDefaultImage" />
    </component>

    <div v-if="images.length > 1" class="d-flex flex-wrap justify-content-center gap-2">
      <button
        v-for="(image, i) in images"
        :key="image.imageId"
        type="button"
        class="thumbnail"
        :class="{ active: index === i }"
        :aria-label="`第 ${i + 1} 張圖片`"
        :aria-pressed="index === i"
        @click="index = i"
      >
        <img :src="image.fileUrl" alt="" loading="lazy" @error="useDefaultImage" />
      </button>
    </div>
  </div>
</template>

<script setup>
import { computed, ref } from 'vue'
import { productImage, useDefaultImage } from '@/utils/productUtils'

const props = defineProps({
  images: { type: Array, required: true },
  productName: { type: String, required: true },
})

const index = ref(0)
const current = computed(() => props.images[index.value])
</script>

<style scoped>
.gallery {
  position: sticky;
  top: calc(var(--header-height) + 24px);
}
.main-image {
  display: flex;
  align-items: center;
  justify-content: center;
  height: 500px;
  margin-bottom: 15px;
  background: #fff;
  border: 1px solid var(--hair);
  border-radius: var(--radius);
  box-shadow: var(--shadow-soft);
  overflow: hidden;
}
a.main-image {
  cursor: zoom-in;
}
.main-image img {
  width: 100%;
  height: 100%;
  object-fit: contain;
}
.thumbnail {
  width: 80px;
  height: 80px;
  padding: 5px;
  background: #fff;
  border: 2px solid var(--button-line);
  border-radius: var(--radius);
  transition: all 0.3s ease;
}
.thumbnail:hover,
.thumbnail.active {
  border-color: #f68b1e;
  box-shadow: 0 0 0 3px rgba(246, 139, 30, 0.2);
}
.thumbnail img {
  width: 100%;
  height: 100%;
  object-fit: contain;
}
@media (max-width: 991.98px) {
  .gallery {
    position: static;
  }
  .main-image {
    height: 340px;
  }
  .thumbnail {
    width: 60px;
    height: 60px;
  }
}
</style>
