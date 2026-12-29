<template>
  <AccountLayout title="我的訂單">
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
        <button type="button" class="btn btn-sm btn-primary ms-2" @click="reload">再試一次</button>
      </div>
      <div v-else-if="loading && !paged.items.length" class="text-center py-5">
        <div class="spinner-border main-color-green-text" role="status"><span class="visually-hidden">載入中</span></div>
      </div>
      <div v-else-if="!paged.items.length" class="alert alert-info text-center fs-5">
        <i class="bi bi-info-circle me-2"></i>目前沒有訂單
      </div>

      <div v-else class="row g-4" data-paged-list>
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
                  <button v-if="order.canPay" type="button" class="btn amber-btn fs-5" :disabled="payingOrderNo !== null || cancellingId !== null || payment.isChecking(order)" @click="pay(order)">
                    <span v-if="payingOrderNo === order.orderNo || payment.isChecking(order)" class="spinner-border spinner-border-sm me-2"></span>
                    <i v-else class="bi bi-credit-card me-2"></i>{{ payment.isChecking(order) ? '正在確認付款…' : '去付款' }}
                  </button>
                  <div v-if="order.payBefore" class="text-center fw-semibold deadline">
                    <i class="bi bi-clock-history me-1"></i>請在 {{ formatDateTime(order.payBefore) }} 前付款，過了會自動取消
                  </div>
                  <button type="button" class="btn btn-primary fs-5" @click="detailModal.open(order.orderId)">
                    <i class="bi bi-eye me-2"></i>查看詳情
                  </button>
                  <button v-if="order.canCancel" type="button" class="btn btn-outline-secondary fs-5" :disabled="cancellingId !== null || payingOrderNo !== null || payment.isChecking(order)" @click="cancel(order)">
                    <span v-if="cancellingId === order.orderId" class="spinner-border spinner-border-sm me-2"></span>
                    <i v-else class="bi bi-x-circle me-2"></i>{{ cancellingId === order.orderId ? '取消中…' : '取消訂單' }}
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

      <PagerBar :page="paged.page" :page-size="paged.pageSize" :total="paged.total" :disabled="loading" @change="go({ page: $event })" />
    </div>

    <ReturnList v-else :order="returnsOf" @show-all="returnsOf = null" />

    <OrderDetailModal ref="detailModal" />
    <ReturnFormModal ref="returnModal" @created="reload" />
  </AccountLayout>
</template>

<script setup>
import { ref } from 'vue'
import AccountLayout from '@/components/account/AccountLayout.vue'
import { http, errorText as messageOf } from '@/api/http'
import PagerBar from '@/components/ui/PagerBar.vue'
import OrderDetailModal from '@/components/modules/ord/OrderDetailModal.vue'
import OrderStatusTag from '@/components/modules/ord/OrderStatusTag.vue'
import ReturnFormModal from '@/components/modules/ord/ReturnFormModal.vue'
import ReturnList from '@/components/modules/ord/ReturnList.vue'
import { usePaymentResult } from '@/composables/modules/ord/usePaymentResult'
import { usePageRestored } from '@/composables/usePageRestored'
import { useRoutedList } from '@/composables/useRoutedList'
import { formatDate, formatDateTime } from '@/utils/dateFormat'
import { submitEcpayForm } from '@/utils/ecpay'
import { formatPrice } from '@/utils/productUtils'
import { confirm, error as showError, success } from '@/utils/sweetalert'

defineOptions({ name: 'OrdersPage' })

/** 後端要先向綠界確認沒有付款，最久約 10 秒 */
const CANCEL_TIMEOUT = 25_000

const { paged, loading, errorText, reload, go, ready } = useRoutedList('/ord/orders', undefined, '讀取訂單失敗')
const payment = usePaymentResult(() => paged.value.items, reload)
ready.then(payment.start)
const tab = ref('orders')
const returnsOf = ref(null)
const payingOrderNo = ref(null)
const cancellingId = ref(null)
const detailModal = ref(null)
const returnModal = ref(null)

usePageRestored(() => {
  payingOrderNo.value = null
  reload()
})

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
    await showError(messageOf(err, '目前無法付款，請稍後再試'))
    reload()
  }
}

async function cancel(order) {
  if (cancellingId.value !== null) return
  const ok = await confirm(
    `訂單 ${order.orderNo} 取消後不能恢復，商品不會放回購物車。用掉的優惠券會退還，使用期限不變。付款頁還開著的話請先關掉，不要再付款。`,
    '要取消這張訂單嗎？',
    { confirmText: '取消訂單', cancelText: '先不要', danger: true },
  )
  if (!ok) return
  cancellingId.value = order.orderId
  try {
    const { data } = await http.post(`/ord/orders/${order.orderId}/cancel`, null, { timeout: CANCEL_TIMEOUT })
    await success(data.data, '訂單已取消')
  } catch (err) {
    await showError(messageOf(err, '沒有收到取消結果，請看訂單目前的狀態，還沒取消的話再試一次'))
  } finally {
    cancellingId.value = null
    reload()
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
