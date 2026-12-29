<!-- 手機與平板的選單：帳戶、商品分類與快速連結。由頁首的按鈕打開 -->
<template>
  <div id="mobile-menu" ref="element" class="mobile-menu offcanvas offcanvas-start" tabindex="-1" aria-labelledby="mobile-menu-title">
    <div class="offcanvas-header deep-bar">
      <h2 id="mobile-menu-title" class="offcanvas-title h5 fw-bold text-white">選單</h2>
      <button type="button" class="btn-close btn-close-white" data-bs-dismiss="offcanvas" aria-label="關閉選單"></button>
    </div>
    <nav class="offcanvas-body" aria-label="手機選單" @click="closeOnLink">
      <h3 class="menu-section">會員</h3>
      <template v-if="auth.isAuthenticated">
        <router-link :to="{ name: 'userme' }" class="menu-item"><i class="bi bi-person"></i>我的帳戶</router-link>
        <router-link :to="{ name: 'orders' }" class="menu-item"><i class="bi bi-bag"></i>我的訂單</router-link>
        <button type="button" class="menu-item" @click="signOut"><i class="bi bi-box-arrow-right"></i>登出</button>
      </template>
      <template v-else>
        <router-link :to="signInLinks.signIn.value" class="menu-item"><i class="bi bi-person"></i>登入</router-link>
        <router-link :to="signInLinks.register.value" class="menu-item"><i class="bi bi-person-plus"></i>註冊</router-link>
      </template>

      <h3 class="menu-section">產品分類</h3>
      <router-link v-for="item in CATEGORIES" :key="item.productTypeId" :to="categoryLink(item.slug)" class="menu-item">
        <img :src="item.icon" alt="" />{{ item.name }}
      </router-link>

      <h3 class="menu-section">快速連結</h3>
      <router-link to="/brands" class="menu-item"><i class="bi bi-award"></i>品牌 A-Z</router-link>
      <router-link v-for="item in QUICK_LINKS" :key="item.name" :to="item.to" class="menu-item"><i class="bi bi-dot"></i>{{ item.name }}</router-link>
    </nav>
  </div>
</template>

<script setup>
import { watch } from 'vue'
import { useRoute } from 'vue-router'
import { useOffcanvas } from '@/composables/useModal'
import { useSignInLinks } from '@/composables/useSignInLinks'
import { useSignOut } from '@/composables/useSignOut'
import { CATEGORIES, QUICK_LINKS, categoryLink } from '@/constants/navigation'
import { useAuthStore } from '@/stores/auth'

const route = useRoute()
const signInLinks = useSignInLinks()
const auth = useAuthStore()
const { element, hide: close } = useOffcanvas()

watch(() => route.fullPath, close)
/** 點到目前這一頁的連結時網址不會變，也要關閉 */
function closeOnLink({ target }) {
  if (target.closest('a')) close()
}

const confirmSignOut = useSignOut()
function signOut() {
  close()
  confirmSignOut()
}
</script>

<style scoped>
.mobile-menu {
  --bs-offcanvas-width: min(85%, 350px);
}
.menu-section {
  margin: 1rem 0 0.5rem;
  padding: 0 0.75rem 0.4rem;
  font-size: 0.9rem;
  font-weight: 700;
  color: var(--main-color);
  border-bottom: 1px solid var(--hair);
}
.menu-section:first-child {
  margin-top: 0;
}
.menu-item {
  display: flex;
  align-items: center;
  gap: 12px;
  width: 100%;
  min-height: 46px;
  padding: 6px 12px;
  color: var(--bs-body-color);
  text-align: left;
  text-decoration: none;
  background: none;
  border: none;
  border-radius: var(--radius-sm);
}
.menu-item:hover,
.menu-item.router-link-exact-active {
  color: var(--main-color);
  background: #e3f3f5;
}
.menu-item img,
.menu-item i {
  width: 32px;
  font-size: 1.2rem;
  text-align: center;
}
</style>
