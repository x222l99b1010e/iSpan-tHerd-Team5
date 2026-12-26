<!-- 健康中心的外框：左邊是選單，小螢幕時收在按鈕裡 -->
<template>
  <div class="d-lg-flex">
    <aside class="sidebar border-end p-3">
      <div class="d-flex justify-content-between align-items-center">
        <h2 class="h5 main-color-green-text mb-0">
          <router-link :to="{ name: 'cnt-home' }" class="text-reset text-decoration-none">健康中心</router-link>
        </h2>
        <button type="button" class="btn btn-sm btn-primary d-lg-none" aria-controls="cnt-menu" :aria-expanded="menuOpen" @click="menuOpen = !menuOpen">
          <i class="bi" :class="menuOpen ? 'bi-x-lg' : 'bi-list'"></i> 選單
        </button>
      </div>

      <nav id="cnt-menu" class="mt-3 d-lg-block" :class="{ 'd-none': !menuOpen }" aria-label="健康中心">
        <section v-for="group in groups" :key="group.name" class="mb-3">
          <button type="button" class="btn w-100 text-start fw-semibold group-button" :aria-expanded="openGroup === group.name" @click="toggle(group.name)">
            <i class="bi me-1" :class="group.icon"></i> {{ group.name }}
            <i class="bi bi-chevron-right float-end arrow" :class="{ open: openGroup === group.name }"></i>
          </button>
          <ul v-show="openGroup === group.name" class="list-unstyled ps-3 mt-1 mb-0 small">
            <li v-for="link in group.links" :key="link.text">
              <router-link :to="link.to" class="menu-link d-flex justify-content-between" :class="{ active: link.active }" @click="menuOpen = false">
                <span>{{ link.text }}</span>
                <span v-if="link.count" class="text-muted">({{ link.count }})</span>
              </router-link>
            </li>
          </ul>
        </section>
      </nav>
    </aside>

    <div class="flex-grow-1 content p-3 p-lg-4">
      <router-view />
    </div>
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { useArticleCategories } from '@/composables/modules/cnt/useArticleCategories'

const ARTICLES = '健康文章'
const NUTRITION = '營養分析'

const route = useRoute()
const { categories, total } = useArticleCategories()

const groups = computed(() => {
  const onList = route.name === 'cnt-articles'
  const categoryId = Number(route.query.categoryId) || null
  return [
    {
      name: ARTICLES,
      icon: 'bi-journal-text',
      links: [
        { text: '全部文章', count: total.value, to: { name: 'cnt-articles' }, active: onList && !categoryId },
        ...categories.value.map(({ id, name, articleCount }) => ({
          text: name,
          count: articleCount,
          to: { name: 'cnt-articles', query: { categoryId: id } },
          active: onList && categoryId === id,
        })),
      ],
    },
    {
      name: NUTRITION,
      icon: 'bi-clipboard-data',
      links: [
        { text: '單項食材分析', to: { name: 'cnt-nutrition' }, active: ['cnt-nutrition', 'cnt-nutrition-detail'].includes(route.name) },
        { text: '多項食材比較', to: { name: 'cnt-nutrition-compare' }, active: route.name === 'cnt-nutrition-compare' },
      ],
    },
  ]
})

const menuOpen = ref(false)
const openGroup = ref('')
const toggle = (name) => (openGroup.value = openGroup.value === name ? '' : name)
watch(
  () => route.name,
  (name) => {
    if (String(name).startsWith('cnt-nutrition')) openGroup.value = NUTRITION
    else if (String(name).startsWith('cnt-article')) openGroup.value = ARTICLES
  },
  { immediate: true },
)
</script>

<style scoped>
/* 內容可以縮到比表格、圖表還窄，寬的部分在自己的區塊裡捲動 */
.content {
  min-width: 0;
}
.sidebar {
  background: rgba(255, 255, 255, 0.7);
}
.group-button {
  color: var(--ink);
  background: var(--button-tint);
  border-color: var(--button-line);
}
.group-button:hover {
  background: #7fc9d5;
}
.arrow {
  transition: transform 0.2s ease;
}
.arrow.open {
  transform: rotate(90deg);
}
.menu-link {
  padding: 6px 10px;
  color: var(--main-color);
  text-decoration: none;
  border-radius: var(--radius-sm);
}
.menu-link:hover {
  background: #e6f2f4;
}
.menu-link.active {
  font-weight: 600;
  color: var(--main-color-dark);
  background: #d2ecef;
  box-shadow: inset 3px 0 0 var(--main-color);
}
@media (min-width: 992px) {
  .sidebar {
    flex: 0 0 240px;
  }
}
</style>
