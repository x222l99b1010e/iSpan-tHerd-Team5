<!-- 頁首：Logo、搜尋、帳戶、訂單與購物車 -->
<template>
  <div class="main-header py-2">
    <div class="header-inner">
      <router-link to="/" class="logo" aria-label="回到首頁">
        <img src="/homePageIcon/tHerd-header.png" alt="tHerd" />
      </router-link>

      <form class="search" role="search" @submit.prevent="search">
        <input v-model="keyword" type="search" class="form-control rounded-pill" placeholder="搜尋所有 tHerd 商品" aria-label="搜尋商品" maxlength="100" />
        <button class="search-btn" aria-label="搜尋"><i class="bi bi-search"></i></button>
      </form>

      <div class="actions">
        <div class="dropdown d-none d-md-block">
          <button type="button" class="btn dropdown-toggle main-color-green" data-bs-toggle="dropdown" data-bs-display="static" aria-expanded="false">
            <i class="bi bi-person me-1"></i>{{ auth.isAuthenticated ? '已登入' : '登入' }}
          </button>
          <ul class="dropdown-menu dropdown-menu-end">
            <template v-if="auth.isAuthenticated">
              <li><router-link class="dropdown-item" :to="{ name: 'userme' }">我的帳戶</router-link></li>
              <li><hr class="dropdown-divider" /></li>
              <li><button type="button" class="dropdown-item" @click="signOut">登出</button></li>
            </template>
            <template v-else>
              <li><router-link class="dropdown-item" :to="{ name: 'userlogin', query: { redirect: route.fullPath } }">登入</router-link></li>
              <li><router-link class="dropdown-item" :to="{ name: 'userregister' }">註冊</router-link></li>
            </template>
          </ul>
        </div>
        <router-link to="/orders" class="btn main-color-green d-none d-md-block"><i class="bi bi-bag me-1"></i>訂單</router-link>
        <router-link to="/cart" class="btn main-color-green position-relative" :aria-label="`購物車，${cart.totalCount} 件商品`">
          <i class="bi bi-cart3"></i><span class="d-none d-md-inline ms-1">購物車</span>
          <span v-if="cart.totalCount" class="position-absolute top-0 start-100 translate-middle badge rounded-pill bg-danger">{{ cart.totalCount }}</span>
        </router-link>
        <button type="button" class="btn main-color-green d-lg-none" data-bs-toggle="offcanvas" data-bs-target="#mobile-menu" aria-label="打開選單">
          <i class="bi bi-list"></i>
        </button>
      </div>
    </div>
  </div>
</template>

<script setup>
import { ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useCartStore } from '@/composables/modules/prod/cartStore'
import { useSignOut } from '@/composables/useSignOut'
import { useAuthStore } from '@/stores/auth'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const cart = useCartStore()
const signOut = useSignOut()

// 登入、登出後換成另一個人的購物車
watch(() => auth.isAuthenticated, cart.refreshCartCount, { immediate: true })

const SEARCH_PAGE = 'product-main-search'
const keyword = ref('')
watch(
  () => route.query.q,
  (q) => {
    if (route.name === SEARCH_PAGE) keyword.value = q ?? ''
  },
  { immediate: true },
)

/** 沒有輸入時列出所有商品 */
const search = () => router.push({ name: SEARCH_PAGE, query: { q: keyword.value.trim() || undefined } })
</script>

<style scoped>
.header-inner {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 1.25rem;
  max-width: 1200px;
  margin: 0 auto;
  padding: 0 15px;
}
.logo img {
  height: 50px;
  width: auto;
}
.actions {
  display: flex;
  align-items: center;
  gap: 1rem;
  margin-left: auto;
}
.actions .btn {
  white-space: nowrap;
}

.search {
  position: relative;
  flex: 1 1 0;
  max-width: 800px;
}
.search input {
  height: 48px;
  padding: 0 60px 0 30px;
}
.search-btn {
  position: absolute;
  top: 50%;
  right: 6px;
  transform: translateY(-50%);
  width: 38px;
  height: 38px;
  color: rgb(0, 112, 131);
  background: none;
  border: none;
  border-radius: 50%;
  transition: all 0.3s ease;
}
.search-btn:hover {
  color: white;
  background-color: rgb(0, 112, 131);
}

/* 小螢幕搜尋欄換到第二行 */
@media (max-width: 991px) {
  .logo img {
    height: 40px;
  }
  .actions {
    gap: 0.6rem;
  }
  .search {
    order: 1;
    flex-basis: 100%;
    max-width: none;
  }
  .search input {
    height: 42px;
    padding-left: 20px;
  }
}
</style>
