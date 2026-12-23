<template>
  <nav class="myaccount-sidebar" aria-label="會員中心">
    <div v-for="group in GROUPS" :key="group.title" class="category">
      <div v-if="group.title" class="category-title">{{ group.title }}</div>
      <ul class="category-links">
        <li v-for="link in group.links" :key="link.name">
          <router-link :to="{ name: link.name }">{{ link.text }}</router-link>
        </li>
      </ul>
    </div>
  </nav>
</template>

<script setup>
const GROUPS = [
  {
    title: '',
    links: [
      { name: 'userme', text: '儀表板' },
      { name: 'orders', text: '訂單' },
      { name: 'account', text: '帳號資訊' },
      { name: 'user-favorites', text: '我的最愛' },
    ],
  },
  { title: '獎勵', links: [{ name: 'rewards', text: '我的優惠券' }] },
  { title: '客服服務', links: [{ name: 'TicketList', text: '客服紀錄' }] },
  { title: '設置', links: [{ name: 'twostep', text: '兩步驟驗證' }] },
]
</script>

<style scoped>
.myaccount-sidebar {
  position: sticky;
  top: calc(var(--header-height) + 24px);
  border: 1px solid rgb(77, 180, 193);
  border-radius: 6px;
  background: #fff;
  padding: 12px 14px;
}

.category {
  margin: 6px 0;
  padding: 6px 0;
  border-bottom: 1px dashed rgba(77, 180, 193, 0.5);
}
.category:last-child {
  border-bottom: none;
}

.category-title {
  font-weight: 700;
  margin-bottom: 6px;
  color: #2c3e50;
}

.category-links {
  list-style: none;
  padding-left: 0;
  margin: 0;
  display: grid;
  gap: 6px;
}

.category-links a {
  display: block;
  padding: 8px 10px;
  border-radius: 4px;

  font-size: 15px;
  line-height: 1.4;
  color: #4a5568;
  text-decoration: none;

  border: 1px solid transparent;
  transition: background-color .2s ease, color .2s ease, border-color .2s ease, padding-left .2s ease;
}

.category-links a:hover {
  background-color: rgba(77, 180, 193, 0.08);
  border-color: rgba(77, 180, 193, 0.35);
  color: #2c3e50;
  padding-left: 12px;
}

/* 目前這一頁 */
.category-links a.router-link-active {
  font-weight: 600;
  color: #2c3e50;
  background-color: rgba(0, 112, 131, 0.08);
  border-color: rgb(77, 180, 193);
  box-shadow: inset 3px 0 0 0 var(--main-color);
}

/* 小螢幕改成一排連結，內容不會被整份選單擠到下面 */
@media (max-width: 992px) {
  .myaccount-sidebar {
    position: static;
    display: flex;
    flex-wrap: wrap;
    gap: 4px;
    padding: 8px;
  }
  .category,
  .category-links {
    display: contents;
  }
  .category-title {
    display: none;
  }
}
</style>
