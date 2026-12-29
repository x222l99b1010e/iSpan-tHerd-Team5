<!-- 會員中心各頁共用的外框：麵包屑、側邊選單與主內容 -->
<template>
  <div class="account-layout container py-4">
    <nav class="crumbs" aria-label="目前位置">
      <router-link :to="{ name: 'userme' }">我的帳戶</router-link>
      <h1 aria-current="page">{{ title }}</h1>
    </nav>
    <div class="columns">
      <MyAccountSidebar />
      <div class="content">
        <slot />
      </div>
    </div>
  </div>
</template>

<script setup>
import MyAccountSidebar from '@/components/account/MyAccountSidebar.vue'

defineProps({
  title: { type: String, required: true },
})
</script>

<style scoped>
.account-layout {
  max-width: 1200px;
}
.crumbs {
  display: flex;
  gap: 8px;
  margin-bottom: 12px;
  color: var(--bs-secondary-color);
  font-size: 14px;
}
.crumbs h1 {
  margin: 0;
  font-size: inherit;
  font-weight: inherit;
  line-height: inherit;
}
.columns {
  display: grid;
  grid-template-columns: 160px minmax(0, 1fr);
  align-items: start;
  gap: 24px;
}

@media (min-width: 1200px) {
  .account-layout {
    padding-left: 112px;
  }
  .columns {
    gap: 60px;
  }
}
@media (max-width: 991.98px) {
  .columns {
    grid-template-columns: minmax(0, 1fr);
    gap: 16px;
  }
}
</style>
