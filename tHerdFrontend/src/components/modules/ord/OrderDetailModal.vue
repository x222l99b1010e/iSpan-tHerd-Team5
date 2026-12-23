<!-- 訂單詳情視窗 -->
<template>
  <div ref="element" class="modal fade" tabindex="-1" aria-labelledby="orderDetailTitle">
    <div class="modal-dialog modal-xl modal-dialog-scrollable">
      <div class="modal-content">
        <div class="modal-header main-color-green">
          <h3 id="orderDetailTitle" class="modal-title main-color-white-text"><i class="bi bi-receipt me-2"></i>訂單詳情</h3>
          <button type="button" class="btn-close btn-close-white" data-bs-dismiss="modal" aria-label="關閉"></button>
        </div>
        <div class="modal-body p-4 bg-light">
          <div v-if="errorText" class="alert alert-danger mb-0">{{ errorText }}</div>
          <div v-else-if="!order" class="text-center py-5">
            <div class="spinner-border main-color-green-text" role="status"><span class="visually-hidden">載入中</span></div>
          </div>
          <template v-else>
            <section class="block">
              <h4 class="block-title"><i class="bi bi-info-circle me-2"></i>訂單 {{ order.orderNo }}</h4>
              <div class="d-flex flex-wrap gap-4 fs-5">
                <div><strong>付款狀態：</strong><OrderStatusTag kind="payment" :code="order.paymentStatus" class="fs-6" /></div>
                <div><strong>配送狀態：</strong><OrderStatusTag kind="shipping" :code="order.shippingStatus" class="fs-6" /></div>
                <div><strong>訂單狀態：</strong><OrderStatusTag kind="order" :code="order.orderStatus" class="fs-6" /></div>
              </div>
            </section>

            <section class="block block-gray">
              <h4 class="block-title"><i class="bi bi-truck me-2"></i>物流進度</h4>
              <div class="order-timeline">
                <div v-for="(step, index) in steps" :key="step.title" class="timeline-step" :class="{ done: step.done }">
                  <div class="timeline-icon"><i :class="step.icon"></i></div>
                  <div class="timeline-content">
                    <div class="timeline-title">{{ step.title }}</div>
                    <div v-if="step.date" class="timeline-date">{{ formatDateTime(step.date) }}</div>
                  </div>
                  <div v-if="index < steps.length - 1" class="timeline-line" :class="{ done: steps[index + 1].done }"></div>
                </div>
              </div>
            </section>

            <section class="block">
              <h4 class="block-title"><i class="bi bi-person-circle me-2"></i>收件資訊</h4>
              <div class="row g-3">
                <div class="col-md-6"><strong>姓名：</strong>{{ order.receiverName }}</div>
                <div class="col-md-6"><strong>電話：</strong>{{ order.receiverPhone }}</div>
                <div class="col-md-6"><strong>配送方式：</strong>{{ order.logisticsName || '未指定' }}</div>
                <div class="col-md-6"><strong>物流單號：</strong>{{ order.trackingNumber || '尚未提供' }}</div>
                <div class="col-12"><strong>地址：</strong>{{ order.receiverAddress }}</div>
              </div>
            </section>

            <section class="block block-gray">
              <h4 class="block-title"><i class="bi bi-box me-2"></i>訂購商品</h4>
              <div class="table-responsive">
                <table class="table table-hover align-middle mb-0">
                  <thead>
                    <tr>
                      <th>商品</th>
                      <th>規格</th>
                      <th class="text-end text-nowrap">單價</th>
                      <th class="text-center text-nowrap">數量</th>
                      <th class="text-end text-nowrap">小計</th>
                    </tr>
                  </thead>
                  <tbody>
                    <tr v-for="item in order.items" :key="item.orderItemId">
                      <td>{{ item.productName }}</td>
                      <td class="text-muted">{{ item.specName || '—' }}</td>
                      <td class="text-end text-nowrap">{{ formatPrice(item.unitPrice) }}</td>
                      <td class="text-center">{{ item.qty }}</td>
                      <td class="text-end text-nowrap">{{ formatPrice(item.unitPrice * item.qty) }}</td>
                    </tr>
                  </tbody>
                </table>
              </div>
            </section>

            <section class="block mb-0">
              <h4 class="block-title"><i class="bi bi-calculator me-2"></i>金額明細</h4>
              <div class="row">
                <dl class="col-md-6 offset-md-6 mb-0 fs-5 amounts">
                  <div><dt>小計</dt><dd>{{ formatPrice(order.subtotal) }}</dd></div>
                  <div v-if="order.discountTotal > 0" class="text-success"><dt>優惠折抵</dt><dd>-{{ formatPrice(order.discountTotal) }}</dd></div>
                  <div><dt>運費</dt><dd>{{ order.shippingFee > 0 ? formatPrice(order.shippingFee) : '免運費' }}</dd></div>
                  <div class="total"><dt>總金額</dt><dd class="main-color-green-text">{{ formatPrice(order.totalAmount) }}</dd></div>
                </dl>
              </div>
            </section>
          </template>
        </div>
      </div>
    </div>
  </div>
</template>

<script setup>
import { computed, ref } from 'vue'
import { http } from '@/api/http'
import { useModal } from '@/composables/useModal'
import OrderStatusTag from '@/components/modules/ord/OrderStatusTag.vue'
import { formatDateTime } from '@/utils/dateFormat'
import { formatPrice } from '@/utils/productUtils'

const { element, show } = useModal()
const order = ref(null)
const errorText = ref('')
let openedId = null

async function open(orderId) {
  openedId = orderId
  order.value = null
  errorText.value = ''
  show()
  try {
    const { data } = await http.get(`/ord/orders/${orderId}`)
    if (openedId === orderId) order.value = data.data
  } catch (err) {
    if (openedId === orderId) errorText.value = err.response?.data?.message || '讀取訂單失敗，請稍後再試'
  }
}
defineExpose({ open })

// 出貨前後的時間沒有紀錄，只標進度，不顯示時間
const PREPARING = ['picking', 'packed']
const SENT = ['shipped', 'shipping', 'returned']
const steps = computed(() => {
  const { shippingStatus, createdDate, deliveredDate } = order.value
  const delivered = shippingStatus === 'delivered' || !!deliveredDate
  const sent = delivered || SENT.includes(shippingStatus)
  return [
    { title: '訂單成立', icon: 'bi bi-check-circle-fill', done: true, date: createdDate },
    { title: '準備出貨', icon: 'bi bi-box-seam', done: sent || PREPARING.includes(shippingStatus) },
    { title: '已出貨', icon: 'bi bi-truck', done: sent },
    { title: '已送達', icon: 'bi bi-house-check-fill', done: delivered, date: deliveredDate },
  ]
})
</script>

<style scoped>
.block {
  margin-bottom: 1.5rem;
  padding: 1.5rem;
  border-radius: 0.375rem;
  background-color: #fff;
}
.block-gray {
  background-color: #e9ecef;
}
.block-title {
  margin-bottom: 1rem;
  font-size: 1.5rem;
  font-weight: 700;
  color: var(--main-color);
}
.amounts > div {
  display: flex;
  justify-content: space-between;
  margin-bottom: 1rem;
}
.amounts dt {
  font-weight: 400;
}
.amounts dd {
  margin: 0;
}
.amounts .total {
  margin-bottom: 0;
  padding-top: 1rem;
  border-top: 1px solid #dee2e6;
  font-size: 1.5rem;
}
.amounts .total dt,
.amounts .total dd {
  font-weight: 700;
}
.order-timeline {
  display: flex;
  justify-content: space-between;
  padding: 1rem;
}
.timeline-step {
  position: relative;
  display: flex;
  flex: 1;
  flex-direction: column;
  align-items: center;
}
.timeline-icon {
  z-index: 2;
  display: flex;
  align-items: center;
  justify-content: center;
  width: 50px;
  height: 50px;
  margin-bottom: 0.75rem;
  border-radius: 50%;
  background-color: #ced4da;
  color: #6c757d;
  font-size: 20px;
}
.timeline-content {
  text-align: center;
}
.timeline-title {
  font-weight: 700;
  color: #6c757d;
}
.timeline-date {
  font-size: 0.85rem;
  font-weight: 600;
}
.timeline-line {
  position: absolute;
  top: 24px;
  left: 50%;
  z-index: 1;
  width: 100%;
  height: 3px;
  background-color: #ced4da;
}
.done > .timeline-icon,
.timeline-line.done {
  background-color: var(--main-color);
  color: #fff;
}
.done .timeline-title,
.done .timeline-date {
  color: var(--main-color);
}
@media (max-width: 768px) {
  .block {
    padding: 1rem;
  }
  .order-timeline {
    flex-direction: column;
    gap: 1rem;
    padding: 0;
  }
  .timeline-step {
    flex-direction: row;
    gap: 0.75rem;
  }
  .timeline-icon {
    margin-bottom: 0;
  }
  .timeline-content {
    text-align: left;
  }
  .timeline-line {
    display: none;
  }
}
</style>
