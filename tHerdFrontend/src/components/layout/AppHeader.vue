<!-- 頁首：Logo、搜尋、帳戶、訂單與購物車 -->
<template>
  <div class="main-header py-2">
    <div class="container header-inner">
      <router-link to="/" class="logo" aria-label="回到首頁">
        <img src="/homePageIcon/tHerd-header.png" alt="tHerd" />
      </router-link>

      <form class="search" role="search" @submit.prevent="search">
        <input v-model="keyword" type="search" class="form-control" placeholder="搜尋所有 tHerd 商品" aria-label="搜尋商品" maxlength="100" />
        <button class="search-btn" aria-label="搜尋"><i class="bi bi-search"></i></button>
      </form>

      <div class="actions">
        <div class="dropdown d-none d-md-block">
          <button type="button" class="btn btn-primary dropdown-toggle" data-bs-toggle="dropdown" data-bs-display="static" aria-expanded="false">
            <i class="bi bi-person me-1"></i>{{ auth.isAuthenticated ? '已登入' : '登入' }}
          </button>
          <ul class="dropdown-menu dropdown-menu-end">
            <template v-if="auth.isAuthenticated">
              <li><router-link class="dropdown-item" :to="{ name: 'userme' }">我的帳戶</router-link></li>
              <li><hr class="dropdown-divider" /></li>
              <li><button type="button" class="dropdown-item" @click="signOut">登出</button></li>
            </template>
            <template v-else>
              <li><router-link class="dropdown-item" :to="signInLinks.signIn.value">登入</router-link></li>
              <li><router-link class="dropdown-item" :to="signInLinks.register.value">註冊</router-link></li>
            </template>
          </ul>
        </div>
        <router-link to="/orders" class="btn btn-primary orders d-none d-md-block"><i class="bi bi-bag me-1"></i>訂單</router-link>
        <router-link to="/cart" class="btn btn-cart position-relative" :aria-label="`購物車，${cart.totalCount} 件商品`">
          <i class="bi bi-cart3"></i><span class="d-none d-md-inline ms-1">購物車</span>
          <span v-if="cart.totalCount" class="position-absolute top-0 start-100 translate-middle badge rounded-pill bg-danger">{{ cart.totalCount }}</span>
        </router-link>
        <button type="button" class="btn btn-primary d-lg-none" data-bs-toggle="offcanvas" data-bs-target="#mobile-menu" aria-label="打開選單">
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
import { useSignInLinks } from '@/composables/useSignInLinks'
import { useSignOut } from '@/composables/useSignOut'
import { useAuthStore } from '@/stores/auth'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const cart = useCartStore()
const signInLinks = useSignInLinks()
const signOut = useSignOut()

// 登入、登出後換成另一個人的購物車
watch(() => auth.isAuthenticated, cart.refreshCartCount, { immediate: true })

const SEARCH_PAGE = 'product-main-search'
const keyword = ref('')
// 其他頁面的網址也有 q（文章、收藏），那不是商品的關鍵字
watch(
  () => [route.name, route.query.q],
  ([name, q]) => (keyword.value = name === SEARCH_PAGE || name === 'product-type-search' ? String(q ?? '') : ''),
  { immediate: true },
)

/** 沒有輸入時列出所有商品 */
const search = () => router.push({ name: SEARCH_PAGE, query: { q: keyword.value.trim() || undefined } })
</script>

<style scoped>
.main-header {
  background: #fff;
}
.header-inner {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 1.25rem;
}
.logo img {
  height: 50px;
  width: auto;
}
.actions {
  display: flex;
  align-items: center;
  gap: 0.6rem;
  margin-left: auto;
}
.actions .btn {
  white-space: nowrap;
}
.orders {
  --metal: linear-gradient(135deg, #12826c 0%, #0f7561 25%, #0c6151 50%, #12826c 75%, #0f7561 100%);
  --bs-btn-border-color: #0f7561;
  --bs-btn-hover-border-color: #0c6151;
  --bs-btn-active-border-color: #0c6151;
}
.badge {
  border: 1px solid #fff;
}

.search {
  position: relative;
  flex: 1 1 0;
  max-width: 800px;
}
.search input {
  height: 44px;
  padding: 0 52px 0 18px;
}
.search-btn {
  position: absolute;
  top: 50%;
  right: 6px;
  transform: translateY(-50%);
  width: 36px;
  height: 34px;
  color: #fff;
  background: var(--main-color);
  border: none;
  border-radius: var(--radius-sm);
  transition: background-color 0.2s ease;
}
.search-btn:hover {
  background: var(--main-color-dark);
}

/* 小螢幕搜尋欄換到第二行 */
@media (max-width: 991.98px) {
  .logo img {
    height: 40px;
  }
  .search {
    order: 1;
    flex-basis: 100%;
    max-width: none;
  }
  .search input {
    height: 42px;
  }
}
</style>
