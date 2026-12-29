<template>
  <nav class="panel myaccount-sidebar" aria-label="會員中心">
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
      { name: 'user-favorites', text: '我的收藏' },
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
  padding: 12px 14px;
}

.category {
  margin: 6px 0;
  padding: 6px 0;
  border-bottom: 1px dashed rgba(var(--cyan-rgb), 0.5);
}
.category:last-child {
  border-bottom: none;
}

.category-title {
  font-weight: 700;
  margin-bottom: 6px;
  color: var(--bs-body-color);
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
  border-radius: var(--radius-sm);

  font-size: 15px;
  line-height: 1.4;
  color: var(--bs-secondary-color);
  text-decoration: none;

  border: 1px solid transparent;
  transition: background-color .2s ease, color .2s ease, border-color .2s ease, padding-left .2s ease;
}

.category-links a:hover {
  background-color: rgba(var(--cyan-rgb), 0.08);
  border-color: rgba(var(--cyan-rgb), 0.35);
  color: var(--bs-body-color);
  padding-left: 12px;
}

/* 目前這一頁 */
.category-links a.router-link-active {
  font-weight: 600;
  color: var(--bs-body-color);
  background-color: rgba(0, 112, 131, 0.08);
  border-color: var(--hair);
  box-shadow: inset 3px 0 0 0 var(--main-color);
}

/* 小螢幕改成一排連結，內容不會被整份選單擠到下面 */
@media (max-width: 991.98px) {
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
