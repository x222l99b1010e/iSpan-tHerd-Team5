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
</style>
