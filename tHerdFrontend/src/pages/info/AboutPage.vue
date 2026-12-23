<template>
  <div class="container about">
    <header class="text-center py-5">
      <h1 class="display-5 fw-bold main-color-green-text">關於 tHerd</h1>
      <p class="lead text-muted mb-0">由一個小組合作完成的保健食品購物網站，是學習網站開發的專題作品。</p>
    </header>

    <div class="alert notice">
      <i class="bi bi-info-circle me-2"></i>{{ DISCLAIMER }}網站上的訂單不會真的出貨。
    </div>

    <section class="py-4">
      <h2 class="h3 fw-bold text-center mb-4">做了哪些功能</h2>
      <div class="row g-4">
        <div v-for="item in FEATURES" :key="item.title" class="col-md-6 col-lg-4">
          <router-link :to="item.to" class="feature">
            <i class="bi icon" :class="item.icon"></i>
            <h3 class="h5 fw-bold">{{ item.title }}</h3>
            <p class="mb-0 text-muted">{{ item.text }}</p>
          </router-link>
        </div>
      </div>
    </section>

    <section class="py-4">
      <h2 class="h3 fw-bold text-center mb-4">使用的技術</h2>
      <dl class="row justify-content-center tech">
        <template v-for="[name, tools] in TECHNOLOGIES" :key="name">
          <dt class="col-sm-3 col-lg-2">{{ name }}</dt>
          <dd class="col-sm-9 col-lg-7">{{ tools }}</dd>
        </template>
      </dl>
    </section>

    <section class="text-center py-4">
      <h2 class="h3 fw-bold mb-3">有問題嗎？</h2>
      <router-link :to="{ name: 'FaqSearch' }" class="btn btn-primary px-4 me-2">看看常見問題</router-link>
      <router-link :to="{ name: 'TicketCreate' }" class="btn btn-outline-primary px-4">聯絡我們</router-link>
    </section>
  </div>
</template>

<script setup>
import { DISCLAIMER } from '@/constants/site'

const FEATURES = [
  { title: '商品與品牌', text: '分類、篩選與排序、商品規格、評價，以及每個品牌自己的介紹頁', icon: 'bi-bag', to: { name: 'product-main-search' } },
  { title: '購物車與訂單', text: '訪客也能放購物車，結帳時計算折扣與運費，之後可以查訂單、申請退換貨', icon: 'bi-cart3', to: { name: 'Cart' } },
  { title: '優惠活動', text: '領取優惠券，每天玩一次翻牌遊戲換折扣', icon: 'bi-ticket-perforated', to: { name: 'mkt-coupons' } },
  { title: '健康中心', text: '健康文章，以及可以搜尋、比較食材的營養資料庫', icon: 'bi-journal-medical', to: { name: 'cnt-home' } },
  { title: '客服中心', text: '搜尋常見問題、送出工單，或直接找線上客服', icon: 'bi-headset', to: { name: 'FaqSearch' } },
  { title: '會員中心', text: '管理個人資料、收藏、推薦碼與兩步驟驗證', icon: 'bi-person', to: { name: 'userme' } },
]

const TECHNOLOGIES = [
  ['前端', 'Vue 3、Vite、Pinia、Bootstrap 5'],
  ['後端', 'ASP.NET Core、EF Core、Dapper、SignalR'],
  ['資料庫', 'SQL Server'],
]
</script>

<style scoped>
.about {
  max-width: 1100px;
}
.notice {
  color: #055160;
  background: #e6f4f6;
  border: 1px solid #b6dde3;
}
.feature {
  display: block;
  height: 100%;
  padding: 1.5rem;
  color: #212529;
  text-decoration: none;
  background: #fff;
  border-radius: 1rem;
  box-shadow: 0 5px 15px rgba(0, 0, 0, 0.08);
  transition: transform 0.3s ease;
}
.feature:hover {
  transform: translateY(-5px);
}
.icon {
  font-size: 2.25rem;
  color: var(--main-color);
}
.tech dt {
  color: var(--main-color);
}
</style>
