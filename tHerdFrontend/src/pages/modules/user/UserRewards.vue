<template>
  <div class="myaccount container py-4 rewards-page">
    <div class="breadcrumb">
      <router-link :to="{ name: 'userme' }">我的帳戶</router-link>
      <span>我的優惠券</span>
    </div>

    <div class="layout">
      <aside class="sidebar">
        <MyAccountSidebar />
      </aside>

      <main class="content">
        <div class="header">
          <h2 class="title">我的優惠券</h2>
          <el-button :loading="loading" @click="load(paged.page)">重新整理</el-button>
        </div>

        <el-radio-group v-model="state" class="toolbar" @change="load(1)">
          <el-radio-button v-for="tab in tabs" :key="tab.value" :value="tab.value">{{ tab.label }}（{{ tab.count }}）</el-radio-button>
        </el-radio-group>

        <div v-if="errorText" class="empty">
          {{ errorText }}
          <el-button link type="primary" @click="load(paged.page)">再試一次</el-button>
        </div>
        <el-skeleton v-else :loading="loading" animated :rows="5">
          <div v-if="!paged.items.length" class="empty">
            <i class="bi bi-ticket-perforated"></i>
            <div class="mt-1">{{ state ? '這個分類沒有優惠券' : '還沒有領過優惠券' }}</div>
            <router-link class="link" :to="{ name: 'mkt-coupons' }">看看可以領的優惠券</router-link>
          </div>

          <div class="list">
            <CouponCard v-for="row in paged.items" :key="row.couponWalletId" :coupon="row" :dimmed="row.state !== 'usable'">
              <template #period>{{ periodText(row) }}</template>
              <el-button v-if="row.state === 'usable'" size="small" @click="use(row)">去使用</el-button>
              <span v-else>{{ row.state === 'used' ? '已使用' : '已失效' }}</span>
            </CouponCard>
          </div>

          <div v-if="paged.total > paged.pageSize" class="pager">
            <el-pagination
              background
              layout="prev, pager, next, jumper"
              :page-size="paged.pageSize"
              :current-page="paged.page"
              :total="paged.total"
              @current-change="load"
            />
          </div>
        </el-skeleton>
      </main>
    </div>
  </div>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import MyAccountSidebar from '@/components/account/MyAccountSidebar.vue'
import CouponCard from '@/components/modules/mkt/CouponCard.vue'
import { usePagedList } from '@/composables/usePagedList'
import { formatDateTime } from '@/utils/dateFormat'

const router = useRouter()
const state = ref('')
const { paged, loading, errorText, load } = usePagedList('/mkt/coupon/wallet', () => ({ state: state.value || undefined }), '讀取優惠券失敗')
onMounted(load)

const tabs = computed(() => {
  const { usable = 0, used = 0, expired = 0 } = paged.value.counts ?? {}
  return [
    { value: '', label: '全部', count: usable + used + expired },
    { value: 'usable', label: '可以使用', count: usable },
    { value: 'used', label: '已使用', count: used },
    { value: 'expired', label: '已失效', count: expired },
  ]
})

function periodText(row) {
  if (row.usedDate) return `${formatDateTime(row.usedDate)} 使用`
  return row.expireDate ? `使用期限 ${formatDateTime(row.expireDate)}` : '沒有使用期限'
}

// 購物車會用這個代碼試算；還沒到門檻時會說明差多少
const use = (row) => router.push({ name: 'Cart', query: { coupon: row.couponCode } })
</script>

<style scoped>
.myaccount, .rewards-page { max-width: 1200px; }
.breadcrumb {
  display:flex; gap:8px; color:#666; font-size:14px; margin-bottom:12px;
  transform: translateX(100px);
}
.breadcrumb a { color:#4183c4; }

.layout {
  display: grid;
  grid-template-columns: 300px 1fr;
  gap: 20px;
  height: calc(100vh - 160px);
}

.sidebar {
  min-width: 0;
  min-height: 0;
  display: flex;
  transform: translateX(100px);
}
.sidebar :deep(.myaccount-sidebar) {
  height: 100%;
}

.content {
  min-width: 0;
  min-height: 0;
  height: 100%;
  overflow: auto;
  padding-right: 4px;
}

.title { font-size:22px; font-weight:700; color:#2c3e50; }

.header {
  display:flex; align-items:center; justify-content:space-between;
  margin-bottom:12px; gap:12px; flex-wrap:wrap;
}

.toolbar { margin-bottom:12px; }

.list { display:flex; flex-direction:column; gap:12px; }

.pager { display:flex; justify-content:center; margin-top:16px; }

.empty { padding:40px 16px; text-align:center; color:#4a5568; }
.empty .link { display:inline-block; margin-top:6px; color:#4183c4; }

@media (max-width: 992px) {
  .layout { grid-template-columns: 1fr; gap: 16px; height: auto; }
  .sidebar { transform: none; }
  .content { height: auto; overflow: visible; }
}
</style>
