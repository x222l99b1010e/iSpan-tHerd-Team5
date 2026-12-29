<template>
  <div class="container my-5">
    <h1 class="text-center page-title mb-4">我的訂單</h1>

    <ul class="nav nav-tabs justify-content-center mb-4">
      <li class="nav-item">
        <button type="button" class="nav-link fs-5 px-4" :class="{ active: tab === 'orders' }" @click="tab = 'orders'">
          <i class="bi bi-box-seam me-2"></i>我的訂單
        </button>
      </li>
      <li class="nav-item">
        <button type="button" class="nav-link fs-5 px-4" :class="{ active: tab === 'returns' }" @click="showReturns(null)">
          <i class="bi bi-arrow-return-left me-2"></i>退換貨申請
        </button>
      </li>
    </ul>

    <div v-if="tab === 'orders'">
      <div v-if="payment.notice.value" class="alert text-center" :class="`alert-${payment.notice.value.style}`" role="status">{{ payment.notice.value.text }}</div>
      <div v-if="errorText" class="alert alert-danger text-center">
        {{ errorText }}
        <button type="button" class="btn btn-sm btn-primary ms-2" @click="load(paged.page)">再試一次</button>
      </div>
      <div v-else-if="loading && !paged.items.length" class="text-center py-5">
        <div class="spinner-border main-color-green-text" role="status"><span class="visually-hidden">載入中</span></div>
      </div>
      <div v-else-if="!paged.items.length" class="alert alert-info text-center fs-5">
        <i class="bi bi-info-circle me-2"></i>目前沒有訂單
      </div>

      <div v-else class="row g-4">
        <div v-for="order in paged.items" :key="order.orderId" class="col-12">
          <div class="card panel-link order-card">
            <div class="card-body p-4">
              <div class="row align-items-center g-3">
                <div class="col-md-7">
                  <h2 class="h3 mb-3 fw-bold main-color-green-text">訂單號碼：{{ order.orderNo }}</h2>
                  <div class="mb-2 text-muted"><i class="bi bi-calendar3 me-2"></i>訂購日期：{{ formatDate(order.createdDate) }}</div>
                  <div class="mb-3 fs-5">
                    <i class="bi bi-currency-dollar me-2 text-muted"></i>總金額：
                    <strong class="main-color-green-text number fs-4">{{ formatPrice(order.totalAmount) }}</strong>
                  </div>
                  <div class="mb-2 d-flex flex-wrap gap-2">
                    <OrderStatusTag kind="payment" :code="order.paymentStatus" />
                    <OrderStatusTag kind="order" :code="order.orderStatus" />
                  </div>
                  <div v-if="order.trackingNumber" class="text-muted small"><i class="bi bi-truck me-2"></i>物流單號：{{ order.trackingNumber }}</div>
                </div>

                <div class="col-md-5 d-flex flex-column gap-2">
                  <button v-if="order.canPay" type="button" class="btn amber-btn fs-5" :disabled="payingOrderNo !== null || payment.isChecking(order)" @click="pay(order)">
                    <span v-if="payingOrderNo === order.orderNo || payment.isChecking(order)" class="spinner-border spinner-border-sm me-2"></span>
                    <i v-else class="bi bi-credit-card me-2"></i>{{ payment.isChecking(order) ? '正在確認付款…' : '去付款' }}
                  </button>
                  <div v-if="order.payBefore" class="text-center fw-semibold deadline">
                    <i class="bi bi-clock-history me-1"></i>請在 {{ formatDateTime(order.payBefore) }} 前付款，過了會自動取消
                  </div>
                  <button type="button" class="btn btn-primary fs-5" @click="detailModal.open(order.orderId)">
                    <i class="bi bi-eye me-2"></i>查看詳情
                  </button>
                  <button v-if="order.canReturn" type="button" class="btn amber-btn fs-5" @click="returnModal.open(order.orderId)">
                    <i class="bi bi-arrow-return-left me-2"></i>申請退換貨
                  </button>
                  <button v-if="order.hasReturns" type="button" class="btn btn-outline-primary fs-5" @click="showReturns(order)">
                    <i class="bi bi-check-circle me-2"></i>查看退換貨申請
                  </button>
                  <div v-if="order.canReturn" class="text-center fw-semibold deadline">
                    <i class="bi bi-clock-history me-1"></i>退換貨期限到 {{ formatDate(order.returnLastDay) }}（{{ daysLeftText(order.returnDaysLeft) }}）
                  </div>
                  <div v-else-if="order.shippingStatus === 'delivered'" class="text-center text-muted">
                    <i class="bi bi-info-circle me-1"></i>{{ order.whyNoReturn }}。<router-link :to="{ name: 'TicketCreate' }">填客服表單</router-link>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>

      <PagerBar :page="paged.page" :page-size="paged.pageSize" :total="paged.total" :disabled="loading" @change="load" />
    </div>

    <ReturnList v-else :order="returnsOf" @show-all="returnsOf = null" />

    <OrderDetailModal ref="detailModal" />
    <ReturnFormModal ref="returnModal" @created="load(paged.page)" />
  </div>
</template>

<script setup>
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { http } from '@/api/http'
import PagerBar from '@/components/ui/PagerBar.vue'
import OrderDetailModal from '@/components/modules/ord/OrderDetailModal.vue'
import OrderStatusTag from '@/components/modules/ord/OrderStatusTag.vue'
import ReturnFormModal from '@/components/modules/ord/ReturnFormModal.vue'
import ReturnList from '@/components/modules/ord/ReturnList.vue'
import { usePaymentResult } from '@/composables/modules/ord/usePaymentResult'
import { usePagedList } from '@/composables/usePagedList'
import { formatDate, formatDateTime } from '@/utils/dateFormat'
import { submitEcpayForm } from '@/utils/ecpay'
import { formatPrice } from '@/utils/productUtils'
import { error as showError } from '@/utils/sweetalert'

defineOptions({ name: 'OrdersPage' })

const { paged, loading, errorText, load } = usePagedList('/ord/orders', undefined, '讀取訂單失敗')
const payment = usePaymentResult(
  () => paged.value.items,
  () => load(paged.value.page),
)
const tab = ref('orders')
const returnsOf = ref(null)
const payingOrderNo = ref(null)
const detailModal = ref(null)
const returnModal = ref(null)

onMounted(async () => {
  window.addEventListener('pageshow', onPageShow)
  await load()
  payment.start()
})
onBeforeUnmount(() => window.removeEventListener('pageshow', onPageShow))

// 從綠界按上一頁回來時，瀏覽器會還原離開前的畫面，要重新讀付款狀態
function onPageShow(event) {
  if (!event.persisted) return
  payingOrderNo.value = null
  load(paged.value.page)
}

function showReturns(order) {
  returnsOf.value = order
  tab.value = 'returns'
}

const daysLeftText = (days) => (days === 0 ? '今天是最後一天' : `還有 ${days} 天`)

async function pay(order) {
  if (payingOrderNo.value) return
  payingOrderNo.value = order.orderNo
  try {
    const { data } = await http.post('/ord/payment/ecpay/create', { orderNo: order.orderNo })
    submitEcpayForm(data.data, order.orderNo)
  } catch (err) {
    payingOrderNo.value = null
    await showError(err.response?.data?.message || '目前無法付款，請稍後再試')
    load(paged.value.page)
  }
}
</script>

<style scoped>
.amber-btn {
  background-color: rgb(255, 193, 7);
  color: #000;
  font-weight: 600;
  transition: all 0.3s;
}
.amber-btn:hover:not(:disabled) {
  background-color: rgb(255, 171, 0);
  transform: translateY(-2px);
  box-shadow: 0 4px 12px rgba(255, 193, 7, 0.4);
}
.deadline {
  color: #856404;
}
.order-card {
  border-left: 5px solid var(--main-color);
}
</style>
