<!-- 我的退換貨申請；帶 order 時只列那一張訂單的 -->
<template>
  <div v-if="order" class="alert alert-info d-flex flex-wrap justify-content-between align-items-center gap-2">
    <span>只列出訂單 <strong>{{ order.orderNo }}</strong> 的申請</span>
    <button type="button" class="btn btn-sm btn-outline-primary" @click="$emit('show-all')">顯示全部申請</button>
  </div>

  <div v-if="errorText" class="alert alert-danger text-center">
    {{ errorText }}
    <button type="button" class="btn btn-sm btn-primary ms-2" @click="load(paged.page)">再試一次</button>
  </div>
  <div v-else-if="loading && !paged.items.length" class="text-center py-5">
    <div class="spinner-border main-color-green-text" role="status"><span class="visually-hidden">載入中</span></div>
  </div>
  <div v-else-if="!paged.items.length" class="alert alert-info text-center fs-5 py-4">
    <i class="bi bi-info-circle me-2"></i>目前沒有退換貨申請
  </div>

  <div v-else class="row g-4">
    <div v-for="request in paged.items" :key="request.returnRequestId" class="col-12">
      <div class="card request-card">
        <div class="card-body p-4">
          <div class="d-flex flex-wrap justify-content-between align-items-start gap-2 mb-3">
            <div>
              <h2 class="mb-2 fw-bold main-color-green-text fs-4">申請單號：{{ request.rmaId }}</h2>
              <p class="mb-0 text-muted fs-5"><i class="bi bi-receipt me-2"></i>訂單號碼：{{ request.orderNo }}</p>
            </div>
            <OrderStatusTag kind="return" :code="request.status" class="fs-6" />
          </div>

          <div class="bg-light p-4 rounded-3">
            <div class="d-flex flex-wrap justify-content-between gap-2 mb-3">
              <span class="fs-5">
                <i class="bi bi-tag me-2"></i>申請類型：
                <strong :class="request.type === 'refund' ? 'text-danger' : 'text-primary'">{{ request.typeText }}</strong>
                <span class="ms-2 badge bg-secondary fs-6">{{ request.isWholeOrder ? '整筆訂單' : '部分商品' }}</span>
              </span>
              <span class="text-muted"><i class="bi bi-clock me-2"></i>{{ formatDateTime(request.createdDate) }}</span>
            </div>

            <ul v-if="request.items.length" class="mb-3">
              <li v-for="(item, index) in request.items" :key="index">
                {{ item.productName }}
                <span class="text-muted">
                  <template v-if="item.specName">{{ item.specName }}　</template>申請 {{ item.qty }} 件<template v-if="item.approvedQty !== null && request.status !== 'rejected'">，核准 {{ item.approvedQty }} 件</template>
                </span>
              </li>
            </ul>

            <p class="mb-0 reason"><i class="bi bi-chat-left-text me-2"></i><strong>申請原因：</strong>{{ request.reasonText }}</p>
            <div v-if="request.reviewComment" class="alert alert-warning mt-3 mb-0 reason">
              <i class="bi bi-exclamation-triangle-fill me-2"></i><strong>審核意見：</strong>{{ request.reviewComment }}
            </div>
          </div>
        </div>
      </div>
    </div>
  </div>

  <PagerBar :page="paged.page" :page-size="paged.pageSize" :total="paged.total" :disabled="loading" @change="load" />
</template>

<script setup>
import { watch } from 'vue'
import PagerBar from '@/components/ui/PagerBar.vue'
import OrderStatusTag from '@/components/modules/ord/OrderStatusTag.vue'
import { usePagedList } from '@/composables/usePagedList'
import { formatDateTime } from '@/utils/dateFormat'

const props = defineProps({ order: { type: Object, default: null } })
defineEmits(['show-all'])

const { paged, loading, errorText, load } = usePagedList('/ord/orders/returns', () => ({ orderId: props.order?.orderId }), '讀取退換貨申請失敗')
watch(
  () => props.order,
  () => load(1),
  { immediate: true },
)
</script>

<style scoped>
.request-card {
  border-left: 5px solid rgb(255, 193, 7);
}
.reason {
  line-height: 1.6;
  overflow-wrap: anywhere;
  white-space: pre-line;
}
</style>
