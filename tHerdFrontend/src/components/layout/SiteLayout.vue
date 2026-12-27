<!-- 一般頁面的外框：橫幅、頁首、選單、內容與頁尾 -->
<template>
  <div class="d-flex flex-column min-vh-100">
    <PromoBanner />
    <header class="site-header"><AppHeader /></header>
    <AppNavigation />
    <MobileMenu />
    <AdMarquee v-if="route.path === '/'" />

    <main class="flex-fill" :class="route.path === '/' ? 'pb-4' : 'py-4'">
      <router-view />
    </main>

    <AppFooter />
    <ScrollToTop />
  </div>
</template>

<script setup>
import { useRoute } from 'vue-router'
import AppFooter from './AppFooter.vue'
import AppHeader from './AppHeader.vue'
import AppNavigation from './AppNavigation.vue'
import MobileMenu from './MobileMenu.vue'
import PromoBanner from '@/components/common/PromoBanner.vue'
import ScrollToTop from '@/components/common/ScrollToTop.vue'
import AdMarquee from '@/components/modules/mkt/AdMarquee.vue'

const route = useRoute()
</script>

<style scoped>
/* 低於 Bootstrap 的側邊選單（1045）與視窗（1055），打開時才不會被頁首蓋住 */
.site-header {
  position: sticky;
  top: 0;
  z-index: 1020;
  border-bottom: 1px solid var(--hair);
}
</style>
