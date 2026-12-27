<!-- 麵包屑：最後一個是目前這一頁 -->
<template>
  <nav class="py-2 border-bottom" aria-label="目前位置">
    <div class="container">
      <ol class="breadcrumb mb-0">
        <li
          v-for="(item, index) in items"
          :key="index"
          class="breadcrumb-item"
          :class="{ active: index === items.length - 1 }"
          :aria-current="index === items.length - 1 ? 'page' : undefined"
        >
          <router-link v-if="item.path && index < items.length - 1" :to="item.path" class="text-decoration-none">{{ item.name }}</router-link>
          <template v-else>{{ item.name }}</template>
        </li>
      </ol>
    </div>
  </nav>
</template>

<script setup>
defineProps({
  /** [{ name, path }]，path 沒有給就只顯示文字 */
  items: { type: Array, required: true },
})
</script>
