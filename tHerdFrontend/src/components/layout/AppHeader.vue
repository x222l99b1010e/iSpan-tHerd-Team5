<template>
  <header class="main-header bg-success text-white py-2">
    <div class="container-fluid">
      <div class="row align-items-center g-2">
        <!-- ✅ Logo區 -->
        <div class="col-6 col-md-2 col-lg-2 d-flex align-items-center flex-shrink-0">

          <router-link
            to="/"
            class="navbar-brand text-white text-decoration-none d-flex align-items-center"
          >
            <img
              src="/homePageIcon/tHerd-header.png"
              alt="tHerd Logo"
              class="img-fluid ms-2 ms-md-4"
              style="max-height: 50px;"
            />
          </router-link>
        </div>

        <!-- ✅ 搜尋欄 (桌機顯示) -->
        <div class="col search-col d-none d-md-flex align-items-center justify-content-center flex-grow-1 flex-shrink-1 flex-basis-0">
          <div class="search-container d-flex align-items-center position-relative w-100">
            <input
              type="text"
              class="form-control form-control-lg rounded-pill pe-5"
              placeholder="搜尋所有 tHerd 商品"
              style="padding-left: 30px;"
              v-model="searchQuery"
              @keyup.enter="handleSearch"
            />
            <button
              class="btn search-btn rounded-circle search-btn d-flex align-items-center justify-content-center"
              @click="handleSearch"
            >
              <i class="bi bi-search"></i>
            </button>
          </div>
        </div>

        <!-- ✅ 桌機右側功能 -->
        <div class="col-auto d-none d-md-flex align-items-center justify-content-end gap-3 flex-shrink-0">
          <!-- 用戶登入 -->
          <div class="dropdown">
            <button
              class="btn btn-md dropdown-toggle main-color-green"
              type="button"
              data-bs-toggle="dropdown"
              data-bs-display="static"
            >
              <i class="bi bi-person me-1 main-color-white-text"></i>
              <span v-if="!isLogin" class="main-color-white-text">登入</span>
              <span v-if="isLogin" class="main-color-white-text">已登入</span>
            </button>
            <ul class="dropdown-menu dropdown-menu-end">
              <li v-if="!isLogin"><a class="dropdown-item"  @click.prevent="$router.push({ name: 'userlogin', query: { redirect: $route.fullPath }})" href="#">登入</a></li>
              <li v-if="!isLogin"><a class="dropdown-item"  @click.prevent="$router.push({ name: 'userregister' })" href="#">註冊</a></li>
              <li v-if="isLogin"><a class="dropdown-item"  @click="onLogout" href="#">登出</a></li>
              <li><hr class="dropdown-divider" /></li>
              <li><a class="dropdown-item"  @click.prevent="$router.push({ name: 'userme' })" href="#">我的帳戶</a></li>
              <!-- 修正完在把我的帳戶新增：v-if="isLogin" -->
            </ul>
          </div>
          <!-- 訂單 -->
          <button class="btn btn-md position-relative main-color-green" @click="goToOrders">
            <i class="bi bi-bag main-color-white-text"></i>
            <span class="main-color-white-text ms-1">訂單</span>
          </button>
          <!-- 購物車 -->
          <button class="btn btn-md position-relative main-color-green" @click="goToCart">
            <i class="bi bi-cart3 me-1 main-color-white-text"></i>
            <span class="main-color-white-text">購物車</span>
            <span
              v-if="cartStore.totalCount > 0"
              class="position-absolute top-0 start-100 translate-middle badge rounded-pill bg-danger"
            >
              {{ cartStore.totalCount }}
            </span>
          </button>
        </div>

        <!-- ✅ 手機版功能（漢堡選單） -->
        <div class="col-6 d-flex justify-content-end d-md-none">
          <button
            class="btn btn-outline-light"
            type="button"
            data-bs-toggle="collapse"
            data-bs-target="#mobileMenu"
            aria-expanded="false"
            aria-controls="mobileMenu"
          >
            <i class="bi bi-list fs-3"></i>
          </button>
        </div>
      </div>

      <!-- ✅ 手機搜尋欄 -->
      <div class="row d-md-none mt-2">
        <div class="col-12">
          <div class="search-container d-flex align-items-center position-relative w-100">
            <input
              type="text"
              class="form-control rounded-pill pe-5"
              placeholder="搜尋所有 tHerd 商品"
              style="padding-left: 20px;"
              v-model="searchQuery"
              @keyup.enter="handleSearch"
            />
            <button
              class="btn btn-outline-primary rounded-circle search-btn d-flex align-items-center justify-content-center"
              @click="handleSearch"
            >
              <i class="bi bi-search"></i>
            </button>
          </div>
        </div>
      </div>

      <!-- ✅ 手機選單 -->
      <div class="collapse mt-2 d-md-none" id="mobileMenu">
        <div class="d-flex flex-column gap-2 align-items-start px-2">
          <button class="btn btn-md w-100 main-color-green text-start">
            <i class="bi bi-person me-2"></i> 登入 / 註冊
          </button>
          <button class="btn btn-md w-100 main-color-green text-start position-relative" @click="goToCart">
            <i class="bi bi-cart3 me-2"></i> 購物車
            <span
              v-if="cartStore.totalCount > 0"
              class="position-absolute top-0 start-100 translate-middle badge rounded-pill bg-danger"
            >
              {{ cartStore.totalCount }}
            </span>
          </button>
          <button class="btn btn-md w-100 main-color-green text-start" @click="goToOrders">
            <i class="bi bi-bag me-2"></i> 訂單
          </button>
        </div>
      </div>
    </div>
  </header>
</template>

<script>
import { Dropdown } from 'bootstrap'
import { mapStores } from 'pinia'
import { useAuthStore } from '@/stores/auth'
import { useCartStore } from '@/composables/modules/prod/cartStore'

export default {
  name: 'AppHeader',

  computed: {
    // 讓 this.authStore 可用，且能即時反應登入狀態
    ...mapStores(useAuthStore),
    isLogin() {
      return this.authStore.isAuthenticated
    },
    // 新增購物車 store (即時紅點)
    ...mapStores(useCartStore),
  },

  data() {
    return {
      searchQuery: '',
      cartCount: 0,
    };
  },

  mounted() {
    // 確保刷新頁面後能從 storage 載回登入狀態
    this.authStore.init?.()

    // 🔹 確保 Pinia 實例已建立後再載入
    this.cartStore.refreshCartCount()

    const btn = this.$el.querySelector('.dropdown > [data-bs-toggle="dropdown"]')
    if (!btn) return

    const inst = Dropdown.getOrCreateInstance(btn, { autoClose: true })

    // 捕獲階段先攔，避免其他全域 click 監聽吃掉事件
    this.__onClickCapture = (e) => {
      e.preventDefault()
      e.stopImmediatePropagation()
      inst.toggle()
    }
    btn.addEventListener('click', this.__onClickCapture, { capture: true })
  },

  beforeUnmount() {
    const btn = this.$el.querySelector('.dropdown > [data-bs-toggle="dropdown"]')
    if (btn && this.__onClickCapture) {
      btn.removeEventListener('click', this.__onClickCapture, { capture: true })
    }
  },
  
  watch: {
    '$route.query.q'(value) {
      if (this.$route.name === 'product-main-search') this.searchQuery = value ?? ''
    },
  },

  methods: {
  handleSearch() {
    const keyword = this.searchQuery?.trim() || ''

    // === 有關鍵字：導向搜尋頁 ===
    if (keyword) {
      const samePage = this.$route.name === 'product-main-search'
      const sameQuery = this.$route.query?.q === keyword
      if (samePage && sameQuery) return

      // 若目前在分類頁（product-type-search），改導到搜尋頁
      this.$router.push({
        name: 'product-main-search',
        query: { q: keyword }
      })
      return
    }

    // 在搜尋頁且清空關鍵字 → 清空結果（避免重覆導航）
    if (this.$route.name === 'product-main-search' && this.$route.query?.q) {
      this.$router.push({ name: 'product-main-search' }) // 不帶 q
      return
    }

    // 沒輸入且不在搜尋頁 → 回首頁（若專案沒有 name: 'home'，改成 path: '/'）
    if (this.$route.name !== 'home') {
      this.$router.push({ name: 'home' })
    }
  },

  goToCart() {
    this.$router.push('/cart'); 
  },

  goToOrders() {
    this.$router.push('/orders'); 
  },
  
  async onLogout() {
      const ok = window.confirm('確定要登出嗎？');
  if (!ok) return; // 使用者按了取消

  await this.authStore.logout();
  this.$router.replace({ name: 'home' });
      
    },
},
};
</script>

<style scoped>
/* ✅ 搜尋按鈕與輸入框整合對齊 */
.search-container .search-btn {
  position: absolute;
  right: 10px;
  top: 50%;
  transform: translateY(-50%);
  width: 40px;
  height: 40px;
}

.main-header img {
  min-width: 120px; /* ✅ 避免被壓扁 */
}


.search-container {
  max-width: 800px;      /* 限制搜尋欄最長不超過 800px */
  width: 100%;           /* 小螢幕時可彈性縮小 */
  margin: 0 auto;        /* 置中 */
  position: relative;
  min-width: 200px;  /* 👉 給它下限 */
  flex: 1 1 auto;
}

.search-btn {
  background-color: rgb(255, 255, 255);
  color: rgb(0,112,131);
  border: none;
  width: 40px;
  height: 40px;
  transition: all 0.5s ease;
}

.search-btn:hover {
  background-color: rgb(0, 112, 131);
  color:rgb(255, 255, 255)
}

/* 🖥️ 桌面 Header 內容置中 */
.main-header .container-fluid {
  max-width: 1200px; /* 可依實際設計調整 */
  margin: 0 auto;
  transition: all 0.3s ease;
}
@media (max-width: 1250px) {
  .main-header .row {
    display: flex;
    flex-wrap: wrap;         /* ✅ 讓搜尋欄換行 */
  }

  .main-header .search-col {
    order: 3;                /* ✅ 掉到第二行 */
    width: 100%;
    justify-content: center;
    margin-top: 10px;
  }

  .search-container {
    max-width: 600px;        /* ✅ 中螢幕縮短 */
  }
}

@media (max-width: 1100px) {
  .search-container {
    max-width: 500px;
  }
}

@media (max-width: 992px) {
  .search-container {
    max-width: 500px; /* 更小螢幕再縮短 */
  }
  .main-header .container-fluid {
    max-width: 100%;
    padding-left: 15px;
    padding-right: 15px;
  }
}


/* ✅ 小螢幕調整 */
@media (max-width: 768px) {
  .main-header img {
    max-height: 40px;
  }
  .btn {
    font-size: 0.9rem;
  }
  .search-container .search-btn {
    width: 35px;
    height: 35px;
  }
  .search-container input {
    font-size: 0.9rem;
  }
}
</style>
