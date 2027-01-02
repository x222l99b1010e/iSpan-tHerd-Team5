<template>
  <AccountLayout title="我的優惠券">
    <div class="d-flex justify-content-between align-items-center gap-3 mb-3">
      <h2 class="h4 fw-bold mb-0">我的優惠券</h2>
      <button type="button" class="btn btn-sm btn-outline-secondary" :disabled="loading" @click="reload">重新整理</button>
    </div>

    <ul class="nav nav-pills flex-wrap gap-1 mb-3">
      <li v-for="tab in tabs" :key="tab.value">
        <button type="button" class="nav-link" :class="{ active: state === tab.value }" :aria-pressed="state === tab.value" @click="go({ state: tab.value })">{{ tab.label }}（{{ tab.count }}）</button>
      </li>
    </ul>

    <div v-if="errorText" class="alert alert-danger d-flex justify-content-between align-items-center" role="alert">
      {{ errorText }}
      <button type="button" class="btn btn-sm btn-outline-danger" @click="reload">再試一次</button>
    </div>
    <div v-else-if="!paged.items.length" class="text-center text-muted py-5">
      <template v-if="loading">載入中…</template>
      <template v-else>
        <i class="bi bi-ticket-perforated"></i>
        <p class="my-1">{{ state ? '這個分類沒有優惠券' : '還沒有領過優惠券' }}</p>
        <router-link :to="{ name: 'mkt-coupons' }">看看可以領的優惠券</router-link>
      </template>
    </div>

    <div v-else class="d-grid gap-3" data-paged-list :class="{ 'opacity-50': loading }">
      <CouponCard v-for="row in paged.items" :key="row.couponWalletId" :coupon="row" :dimmed="row.state !== 'usable'">
        <template #period>{{ periodText(row) }}</template>
        <button v-if="row.state === 'usable'" type="button" class="use-btn" @click="use(row)">去使用</button>
        <span v-else>{{ stateText(row) }}</span>
      </CouponCard>
    </div>
    <PagerBar :page="paged.page" :page-size="paged.pageSize" :total="paged.total" :disabled="loading" @change="go({ page: $event })" />
  </AccountLayout>
</template>

<script setup>
import { computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AccountLayout from '@/components/account/AccountLayout.vue'
import CouponCard from '@/components/modules/mkt/CouponCard.vue'
import PagerBar from '@/components/ui/PagerBar.vue'
import { useRoutedList } from '@/composables/useRoutedList'
import { formatDateTime } from '@/utils/dateFormat'

const route = useRoute()
const router = useRouter()
const state = computed(() => String(route.query.state ?? ''))
const { paged, loading, errorText, reload, go } = useRoutedList('/mkt/coupon/wallet', () => ({ state: state.value || undefined }), '讀取優惠券失敗')

const tabs = computed(() => {
  const { usable = 0, used = 0, upcoming = 0, expired = 0 } = paged.value.counts ?? {}
  return [
    { value: '', label: '全部', count: usable + used + upcoming + expired },
    { value: 'usable', label: '可以使用', count: usable },
    // 很少有券是這個狀態，有的時候才顯示分頁
    ...(upcoming || state.value === 'upcoming' ? [{ value: 'upcoming', label: '尚未開始', count: upcoming }] : []),
    { value: 'used', label: '已使用', count: used },
    { value: 'expired', label: '已失效', count: expired },
  ]
})

function periodText(row) {
  if (row.usedDate) return `${formatDateTime(row.usedDate)} 使用`
  if (row.state === 'upcoming') return `${formatDateTime(row.startDate)} 起可以使用`
  if (row.isDisabled) return '這張優惠券已經停用'
  return row.expireDate ? `使用期限 ${formatDateTime(row.expireDate)}` : '沒有使用期限'
}

function stateText(row) {
  if (row.state === 'used') return '已使用'
  if (row.state === 'upcoming') return '尚未開始'
  return row.isDisabled ? '已停用' : '已失效'
}

// 購物車會用這個代碼試算；還沒到門檻時會說明差多少
const use = (row) => router.push({ name: 'Cart', query: { coupon: row.couponCode } })
</script>
