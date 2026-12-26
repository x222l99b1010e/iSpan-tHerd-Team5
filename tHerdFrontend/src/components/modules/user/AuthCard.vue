<!-- 登入、忘記密碼這類單獨一張卡片的頁面共用的外框 -->
<template>
  <div class="auth-page container py-4">
    <div class="text-center mb-3">
      <router-link :to="{ name: 'home' }">
        <img src="/homePageIcon/tHerd-header.png" alt="tHerd 首頁" class="logo img-fluid" />
      </router-link>
      <h1 class="h4 mt-3 mb-1">{{ title }}</h1>
      <p v-if="intro" class="text-muted mb-0">{{ intro }}</p>
    </div>
    <div class="card p-3 p-md-4">
      <slot />
    </div>
  </div>
</template>

<script setup>
defineProps({
  title: { type: String, required: true },
  intro: { type: String, default: '' },
})
</script>

<style scoped>
.auth-page {
  max-width: 540px;
}
.logo {
  max-height: 50px;
}
/* Chrome 自動帶入帳密時，點過頁面之前固定用 13.333px 顯示，之後才換成欄位的 16px，字會突然變大。
   字級改成 13.333px 再放大 1.2 倍，前後就一樣大；內距與圓角除以 1.2，欄位的大小不變 */
.auth-page :deep(.form-control:not(.form-control-lg):autofill) {
  --bs-border-radius: calc(0.375rem / 1.2);
  zoom: 1.2;
  padding: calc(0.375rem / 1.2) calc(0.75rem / 1.2);
  font-size: calc(1rem / 1.2);
}
</style>
