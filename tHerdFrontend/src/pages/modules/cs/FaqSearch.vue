<!-- 常見問題。搜尋的字（q）放在網址上；網址也可以指定要打開哪一則（id） -->
<template>
  <div class="py-5">
    <div class="container narrow">
      <h1 class="h2 text-center mb-4 main-color-green-text">常見問題</h1>
      <FaqSearchBox class="mb-4" :keyword="keyword" @search="go({ q: $event || undefined })" @pick="show($event.faqId)" />
    </div>

    <div v-if="!keyword" class="quick-area">
      <div class="container narrow">
        <div class="row g-3 justify-content-center text-center">
          <div v-for="action in QUICK_ACTIONS" :key="action.text" class="col-6 col-sm-3">
            <router-link :to="action.to" class="quick-card d-block text-decoration-none main-color-green-text fw-semibold">
              <span class="quick-icon"><i class="bi" :class="action.icon" aria-hidden="true"></i></span>
              {{ action.text }}
            </router-link>
          </div>
        </div>
      </div>
    </div>

    <div class="container narrow mt-4">
      <div v-if="loadError" class="text-center py-5">
        <p class="text-danger">{{ loadError }}</p>
        <button type="button" class="btn btn-primary" @click="load">重新載入</button>
      </div>
      <p v-else-if="loading" class="text-center text-muted py-5">載入中…</p>

      <section v-else-if="keyword">
        <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-2">
          <h2 class="h5 mb-0">「{{ keyword }}」找到 {{ results.length }} 則</h2>
          <button type="button" class="btn btn-sm btn-outline-secondary" @click="go({})">看全部分類</button>
        </div>
        <FaqItem v-for="faq in results" :id="`faq-${faq.faqId}`" :key="faq.faqId" :faq="faq" show-category :open="faq.faqId === openId" @toggle="toggle(faq.faqId)" />
        <p v-if="!results.length" class="text-center text-muted py-4">沒有符合的常見問題。換個說法試試，或從下方直接問客服。</p>
      </section>

      <section v-else>
        <h2 class="section-title h5">幫助文章</h2>
        <div v-for="group in groups" :key="group.categoryId" class="border-bottom">
          <button type="button" class="category" :aria-expanded="group.categoryId === openCategory" @click="openCategory = group.categoryId === openCategory ? null : group.categoryId">
            <span class="fw-bold">{{ group.categoryName }}</span>
            <i class="bi" :class="group.categoryId === openCategory ? 'bi-dash-lg' : 'bi-plus-lg'" aria-hidden="true"></i>
          </button>
          <div v-if="group.categoryId === openCategory" class="pb-3">
            <FaqItem v-for="faq in group.faqs" :id="`faq-${faq.faqId}`" :key="faq.faqId" :faq="faq" :open="faq.faqId === openId" @toggle="toggle(faq.faqId)" />
          </div>
        </div>
        <p v-if="!groups.length" class="text-center text-muted py-4">目前沒有常見問題</p>
      </section>

      <h2 class="h4 fw-bold text-center mt-5 mb-3">還有其他問題嗎？</h2>
      <ContactOptions />
    </div>
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { errorText } from '@/api/http'
import { getFaqGroups, searchFaqs } from '@/api/modules/cs/faqs'
import ContactOptions from '@/components/modules/cs/ContactOptions.vue'
import FaqItem from '@/components/modules/cs/FaqItem.vue'
import FaqSearchBox from '@/components/modules/cs/FaqSearchBox.vue'

const QUICK_ACTIONS = [
  { text: '追蹤我的訂單', icon: 'bi-truck', to: '/orders' },
  { text: '修改或取消訂單', icon: 'bi-receipt', to: { name: 'FaqSearch', query: { q: '取消訂單' } } },
  { text: '忘記密碼', icon: 'bi-lock', to: { name: 'userforgot' } },
  { text: '我的客服紀錄', icon: 'bi-chat-left-text', to: { name: 'TicketList' } },
]

const route = useRoute()
const router = useRouter()
const keyword = computed(() => String(route.query.q ?? '').trim().slice(0, 100))
const openId = ref(null)

const go = (query) => router.push({ query })

const toggle = (faqId) => (openId.value = faqId === openId.value ? null : faqId)

function show(faqId) {
  if (Number(route.query.id) === faqId && !keyword.value) openFromLink()
  else go({ id: faqId })
}

const groups = ref([])
const results = ref([])
const loading = ref(false)
const loadError = ref('')
const openCategory = ref(null)
let latest = 0

async function load() {
  const current = ++latest
  loading.value = true
  loadError.value = ''
  try {
    const data = keyword.value ? await searchFaqs(keyword.value) : await getFaqGroups()
    if (current !== latest) return
    if (keyword.value) results.value = data
    else groups.value = data
    loading.value = false
    openFromLink()
  } catch (err) {
    if (current !== latest) return
    loading.value = false
    loadError.value = errorText(err, '常見問題讀取失敗，請稍後再試')
  }
}
watch(keyword, load, { immediate: true })

// 從建議或連結指定某一則：打開它的分類，不在畫面上就捲過去
async function openFromLink() {
  const faqId = Number(route.query.id)
  const group = groups.value.find((g) => g.faqs.some((faq) => faq.faqId === faqId))
  if (keyword.value || !group) return

  openCategory.value = group.categoryId
  openId.value = faqId
  // 換網址時路由會先捲回頁首，等它捲完
  await new Promise((resolve) => setTimeout(resolve))
  const element = document.getElementById(`faq-${faqId}`)
  if (element?.getBoundingClientRect().top > window.innerHeight - 120) element.scrollIntoView({ behavior: 'smooth' })
}
watch(() => route.query.id, openFromLink)
</script>

<style scoped>
.narrow {
  max-width: 880px;
}
.quick-area {
  padding: 28px 0;
  background: #f8faf8;
}
.quick-card {
  height: 100%;
  padding: 18px 8px;
  background: #fff;
  border: 1px solid #e8ece8;
  border-radius: 16px;
  transition:
    transform 0.12s ease,
    box-shadow 0.12s ease;
}
.quick-card:hover {
  box-shadow: 0 6px 16px rgba(0, 0, 0, 0.06);
  transform: translateY(-2px);
}
.quick-icon {
  display: flex;
  justify-content: center;
  align-items: center;
  width: 72px;
  height: 72px;
  margin: 0 auto 8px;
  font-size: 2rem;
  border: 1px solid #e8ece8;
  border-radius: 50%;
}
.section-title {
  display: flex;
  align-items: center;
  gap: 0.75rem;
}
.section-title::before,
.section-title::after {
  flex: 1;
  height: 1px;
  content: '';
  background: #e6e6e6;
}
.category {
  display: flex;
  justify-content: space-between;
  align-items: center;
  width: 100%;
  padding: 16px 4px;
  text-align: left;
  background: none;
  border: 0;
}
</style>
