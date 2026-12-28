<template>
  <div class="container my-5">
    <div class="d-flex align-items-center mb-4">
      <i class="bi bi-cart3 me-3 main-color-green-text" style="font-size: 2rem"></i>
      <h1 class="h2 page-title mb-0">購物車</h1>
    </div>

    <div v-if="state === 'loading'" class="text-center py-5">
      <div class="spinner-border main-color-green-text" role="status">
        <span class="visually-hidden">載入中</span>
      </div>
    </div>

    <div v-else-if="state === 'guest'" class="text-center py-5">
      <i class="bi bi-person-circle big-icon"></i>
      <p class="h4 mt-3 text-muted">登入後才能查看購物車與結帳</p>
      <button type="button" class="btn btn-primary mt-3" @click="goLogin">登入</button>
    </div>

    <div v-else-if="state === 'error'" class="text-center py-5">
      <i class="bi bi-exclamation-triangle big-icon"></i>
      <p class="h4 mt-3 text-muted">購物車讀取失敗，商品還在，請再試一次</p>
      <button type="button" class="btn btn-primary mt-3" @click="load()">重新載入</button>
    </div>

    <div v-else-if="items.length === 0" class="text-center py-5">
      <i class="bi bi-cart-x big-icon"></i>
      <p class="h4 mt-3 text-muted">購物車是空的</p>
      <button type="button" class="btn btn-primary mt-3" @click="continueShopping">
        <i class="bi bi-arrow-left"></i> 繼續購物
      </button>
    </div>

    <div v-else class="row g-4">
      <!-- 左側：商品列表 -->
      <div class="col-lg-8">
        <div
          v-for="item in items"
          :key="item.cartItemId"
          class="panel p-4 mb-3 d-flex flex-wrap justify-content-between align-items-center gap-3"
          :class="{ 'disabled-item': !item.isValid }"
        >
          <div class="flex-grow-1 item-info">
            <h2 class="h5 fw-bold mb-1" :class="{ 'text-muted': !item.isValid }">
              {{ item.productName }}
            </h2>
            <p v-if="item.skuName" class="text-muted mb-1">
              <i class="bi bi-tag"></i> 規格：{{ item.skuName }}
            </p>
            <div v-if="!item.isValid" class="text-danger fw-bold mb-2">
              <i class="bi bi-x-circle-fill"></i> {{ item.disabledReason }}
            </div>
            <div
              v-if="item.unitPrice > item.salePrice"
              class="text-muted text-decoration-line-through small"
            >
              {{ formatPrice(item.unitPrice) }}
            </div>
            <div class="text-danger fw-bold fs-5 mb-0 number">{{ formatPrice(item.salePrice) }}</div>
          </div>

          <div class="d-flex align-items-center item-actions">
            <div class="quantity-row">
              <button
                type="button"
                class="qty-btn"
                aria-label="減少數量"
                :disabled="locked"
                @click="decrease(item)"
              >
                -
              </button>
              <span class="qty number" :class="{ 'text-muted': !item.isValid }">{{ item.quantity }}</span>
              <button
                type="button"
                class="qty-btn"
                aria-label="增加數量"
                :disabled="locked || !item.isValid || item.quantity >= maxQty(item)"
                @click="setQty(item, item.quantity + 1)"
              >
                +
              </button>
            </div>
            <div
              class="fw-bold fs-4 text-end line-total number"
              :class="item.isValid ? 'main-color-green-text' : 'text-muted'"
            >
              {{ formatPrice(item.salePrice * item.quantity) }}
            </div>
            <button
              type="button"
              class="btn btn-outline-danger btn-sm"
              aria-label="移除商品"
              :disabled="locked"
              @click="remove(item)"
            >
              <i class="bi bi-trash"></i>
            </button>
          </div>
        </div>
      </div>

      <!-- 右側：訂單摘要 -->
      <div class="col-lg-4">
        <div class="card p-4 summary-card">
          <h2 class="h5 fw-bold mb-4 main-color-green-text"><i class="bi bi-receipt"></i> 訂單摘要</h2>

          <div v-if="invalidCount > 0" class="alert alert-warning mb-3">
            <i class="bi bi-exclamation-triangle"></i>
            {{
              canCheckout
                ? `有 ${invalidCount} 項商品目前不能買，不會算進這次的金額，結帳後仍留在購物車`
                : '購物車裡的商品目前都不能買'
            }}
          </div>

          <template v-if="canCheckout">
            <label for="couponInput" class="fw-bold mb-2">優惠券代碼</label>
            <form v-if="!amount.coupon" class="input-group mb-2" @submit.prevent="applyCoupon(couponInput)">
              <input
                id="couponInput"
                v-model.trim="couponInput"
                type="text"
                class="form-control"
                maxlength="50"
                placeholder="請輸入優惠券代碼"
                :disabled="locked"
              />
              <button type="submit" class="btn btn-primary" :disabled="locked || !couponInput">
                套用
              </button>
            </form>
            <div v-else class="applied-coupon-box mb-2 d-flex align-items-center justify-content-between">
              <div class="d-flex align-items-center">
                <i class="bi bi-ticket-perforated-fill text-success me-2 fs-5"></i>
                <div>
                  <div class="fw-bold">已套用：{{ amount.coupon.couponName }}</div>
                  <div class="text-muted small">{{ amount.coupon.couponCode }}</div>
                </div>
              </div>
              <button
                type="button"
                class="btn btn-sm btn-outline-danger"
                aria-label="取消使用優惠券"
                title="取消使用優惠券"
                :disabled="locked"
                @click="load({ code: '' })"
              >
                <i class="bi bi-x-lg"></i>
              </button>
            </div>
            <div v-if="couponMessage" class="text-danger small mb-2" role="alert">{{ couponMessage }}</div>

            <button
              type="button"
              class="btn btn-outline-primary w-100 mb-3"
              :disabled="locked || !amount.betterCoupon"
              @click="applyCoupon(amount.betterCoupon.couponCode)"
            >
              <i class="bi bi-lightning-charge"></i>
              {{ amount.betterCoupon ? '自動套用最優惠券' : '目前沒有折更多的優惠券' }}
            </button>
            <CouponHint
              v-if="couponHint"
              :offer="couponHint"
              :subtotal="amount.subtotal"
              :current-discount="amount.discount"
              :disabled="locked"
              @use="applyCoupon"
            />

            <hr />

            <template v-if="amount.listTotal > amount.subtotal">
              <div class="summary-row">
                <span>商品原價</span>
                <span class="text-muted text-decoration-line-through">{{ formatPrice(amount.listTotal) }}</span>
              </div>
              <div class="summary-row text-success">
                <span>商品優惠</span>
                <span>-{{ formatPrice(amount.listTotal - amount.subtotal) }}</span>
              </div>
            </template>
            <div class="summary-row fw-bold">
              <span>商品小計</span>
              <span>{{ formatPrice(amount.subtotal) }}</span>
            </div>
            <div v-for="line in amount.brandDiscounts" :key="line.brandId" class="summary-row text-success">
              <span>{{ line.brandName }} {{ foldText(line.rate) }}</span>
              <span>-{{ formatPrice(line.amount) }}</span>
            </div>
            <div v-if="amount.coupon" class="summary-row text-success">
              <span>優惠券折扣</span>
              <span>-{{ formatPrice(amount.discount) }}</span>
            </div>
            <div class="summary-row mb-0">
              <span>運費</span>
              <span v-if="amount.shippingError" class="text-danger">不能寄送</span>
              <span v-else-if="amount.shippingFee === 0" class="text-success">免運</span>
              <span v-else>{{ formatPrice(amount.shippingFee) }}</span>
            </div>

            <div v-if="amount.needMoreForFreeShipping > 0" class="free-shipping-hint mt-2 mb-3">
              <div class="mb-2 hint-text">
                <i class="bi bi-truck me-2"></i>
                再購買
                <strong class="amount-highlight-shipping">{{ formatPrice(amount.needMoreForFreeShipping) }}</strong>
                即可免運
              </div>
              <ProgressBar :value="amount.subtotal" :max="amount.freeShippingThreshold" color="orange" />
            </div>
            <div v-else class="free-shipping-achieved mt-2 mb-3">
              <i class="bi bi-check-circle-fill me-2"></i>已達免運門檻！
            </div>

            <hr />

            <div class="summary-row align-items-center">
              <span class="h5 fw-bold mb-0">應付金額</span>
              <span class="fs-2 lh-1 text-danger fw-bold mb-0 number">{{ formatPrice(amount.total) }}</span>
            </div>

            <div v-if="cart.blockedMessage" class="alert alert-warning mt-4 mb-0" role="alert">
              {{ cart.blockedMessage }}（<router-link :to="{ name: 'TicketCreate' }">客服表單</router-link>）。
            </div>
            <form class="mt-4" @submit.prevent="checkout">
              <label for="logistics" class="fw-bold mb-2">配送方式</label>
              <select
                id="logistics"
                class="form-select"
                :class="{ 'is-invalid': amount.shippingError }"
                aria-describedby="logistics-error"
                :value="cart.logisticsId"
                :disabled="locked"
                @change="load({ logistics: Number($event.target.value) })"
              >
                <option v-for="l in cart.logistics" :key="l.logisticsId" :value="l.logisticsId" :disabled="!l.canShip">
                  {{ l.name }}{{ l.canShip ? '' : '｜不能寄這個重量' }}
                </option>
              </select>
              <div v-if="amount.shippingError" id="logistics-error" class="text-danger small mt-1" role="alert">
                {{ amount.shippingError }}
              </div>

              <div class="d-flex justify-content-between align-items-center mt-3 mb-2">
                <span class="fw-bold">收件人資訊</span>
                <button
                  v-if="isDev"
                  type="button"
                  class="btn btn-sm btn-outline-secondary"
                  :disabled="locked"
                  @click="fillDemo"
                >
                  Demo 一鍵填入
                </button>
              </div>
              <input
                v-model.trim="receiver.name"
                type="text"
                class="form-control mb-3"
                placeholder="收件人姓名"
                aria-label="收件人姓名"
                autocomplete="name"
                maxlength="50"
                required
                :disabled="locked"
              />
              <input
                v-model.trim="receiver.phone"
                type="tel"
                class="form-control mb-3"
                placeholder="收件人電話"
                aria-label="收件人電話"
                autocomplete="tel"
                maxlength="20"
                required
                :disabled="locked"
              />
              <input
                v-model.trim="receiver.address"
                type="text"
                class="form-control mb-3"
                placeholder="收件地址"
                aria-label="收件地址"
                autocomplete="street-address"
                maxlength="100"
                required
                :disabled="locked"
              />

              <button
                type="submit"
                class="btn btn-primary w-100 py-3 mt-3"
                :disabled="locked || !!amount.shippingError || !!cart.blockedMessage"
              >
                <template v-if="checkingOut">
                  <span class="spinner-border spinner-border-sm me-2"></span>正在前往綠界付款
                </template>
                <template v-else><i class="bi bi-credit-card"></i> 前往結帳</template>
              </button>
            </form>
          </template>

          <button
            type="button"
            class="btn btn-outline-primary w-100 py-3 mt-2"
            :disabled="checkingOut"
            @click="continueShopping"
          >
            <i class="bi bi-arrow-left"></i> 繼續購物
          </button>
        </div>
      </div>
    </div>
  </div>
</template>

<script setup>
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { http } from '@/api/http'
import CouponHint from '@/components/modules/ord/CouponHint.vue'
import ProgressBar from '@/components/modules/ord/ProgressBar.vue'
import { useCartStore } from '@/composables/modules/prod/cartStore'
import { useAuthStore } from '@/stores/auth'
import { submitEcpayForm } from '@/utils/ecpay'
import { foldText, formatPrice } from '@/utils/productUtils'
import { MAX_QTY_PER_ITEM as MAX_QTY } from '@/constants/cart'
import { confirm, error as showError, warning } from '@/utils/sweetalert'

defineOptions({ name: 'CartPage' })

const isDev = import.meta.env.DEV

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const cartStore = useCartStore()

const state = ref('loading')
const cart = ref(null)
const busy = ref(false)
const checkingOut = ref(false)
const couponInput = ref('')
const couponMessage = ref('')
const emptyReceiver = () => ({ name: '', phone: '', address: '' })
const receiver = reactive(emptyReceiver())

const items = computed(() => cart.value?.items ?? [])
const amount = computed(() => cart.value?.amount ?? {})
const validItems = computed(() => items.value.filter((i) => i.isValid))
const invalidCount = computed(() => items.value.length - validItems.value.length)
const canCheckout = computed(() => validItems.value.length > 0)
const locked = computed(() => busy.value || checkingOut.value)
const couponHint = computed(() => amount.value.betterCoupon ?? amount.value.nextCoupon)

const maxQty = (item) => Math.min(MAX_QTY, item.stockQty)
const messageOf = (err, fallback) => err.response?.data?.message || fallback
const memberId = () => auth.user?.id

// 金額一律用後端算好的，和結帳是同一支計算。只有真的折到的券會留著，結帳時才帶出去
async function load({ code = amount.value.coupon?.couponCode ?? '', logistics = cart.value?.logisticsId } = {}) {
  if (!auth.isAuthenticated) {
    state.value = 'guest'
    return
  }
  if (!cart.value) state.value = 'loading'
  busy.value = true
  const member = memberId()
  try {
    const { data } = await http.get('/ord/cart/get', {
      params: { couponCode: code || undefined, logisticsId: logistics || undefined },
    })
    if (member !== memberId()) return
    cart.value = data.data
    couponMessage.value = code ? (data.data.amount.couponMessage ?? '') : ''
    if (code) couponInput.value = data.data.amount.coupon ? '' : code
    state.value = 'ready'
  } catch (err) {
    console.error('載入購物車失敗', err)
    if (member !== memberId()) return
    cart.value = null
    state.value = 'error'
  } finally {
    // 換人之後由新的那一次讀取接手
    if (member === memberId()) busy.value = false
  }
}

const applyCoupon = (code) => load({ code })

async function change(request, fallback) {
  busy.value = true
  let failure = null
  try {
    await request()
  } catch (err) {
    console.error(fallback, err)
    failure = messageOf(err, fallback)
  }
  await load()
  cartStore.refreshCartCount()
  if (failure) await showError(failure)
}

const setQty = (item, qty) =>
  change(() => http.put(`/ord/cart/update/${item.cartItemId}`, { qty }), '數量沒有改成功，請再試一次')

const decrease = (item) => (item.quantity === 1 ? remove(item) : setQty(item, item.quantity - 1))

async function remove(item) {
  if (!(await confirm(`要把「${item.productName}」移出購物車嗎？`, '移除商品'))) return
  await change(() => http.delete(`/ord/cart/remove/${item.cartItemId}`), '商品沒有移除成功，請再試一次')
}

async function checkout() {
  if (locked.value) return
  checkingOut.value = true
  let result
  try {
    const { data } = await http.post('/ord/cart/checkout', {
      cartItems: validItems.value.map((i) => ({ skuId: i.skuId, quantity: i.quantity })),
      receiverName: receiver.name,
      receiverPhone: receiver.phone,
      receiverAddress: receiver.address,
      couponCode: amount.value.coupon?.couponCode ?? null,
      logisticsId: cart.value.logisticsId,
      expectedTotal: amount.value.total,
    })
    result = data.data
  } catch (err) {
    console.error('結帳失敗', err)
    checkingOut.value = false
    await load()
    // 沒有收到回應時，訂單可能已經成立
    await (err.response
      ? showError(messageOf(err, '結帳失敗，請稍後再試'), '結帳沒有完成')
      : warning('沒有收到伺服器的回應，請先到「我的訂單」確認訂單有沒有成立，再決定要不要重新結帳'))
    return
  }

  // 訂單已經成立，離開這一頁之前不能再按
  try {
    submitEcpayForm(result.ecpayFormHtml, result.orderNo)
  } catch (err) {
    console.error('無法前往綠界', err)
    await warning(`訂單 ${result.orderNo} 已成立，但是無法開啟付款頁，請到「我的訂單」按「去付款」`)
    router.push({ name: 'orders' })
  }
}

async function prefillReceiver() {
  if (!auth.isAuthenticated) return
  const id = memberId()
  try {
    const { data } = await http.get('/user/me/detail')
    if (id !== memberId()) return
    const member = data.data
    receiver.name ||= member.name ?? ''
    receiver.phone ||= member.phoneNumber ?? ''
    receiver.address ||= member.address ?? ''
  } catch (err) {
    // 帶不出會員資料時由客人自己填
    console.error('載入會員資料失敗', err)
  }
}

function fillDemo() {
  Object.assign(receiver, { name: '測試人員', phone: '0912345678', address: '桃園市中壢區新生路二段421號' })
}

const goLogin = () => router.push({ name: 'userlogin', query: { redirect: route.fullPath } })
const continueShopping = () => router.push({ name: 'home' })

// 從我的優惠券按「去使用」過來時直接套用，網址上的代碼用過就拿掉
async function openCart() {
  const { coupon, ...query } = route.query
  await load(typeof coupon === 'string' ? { code: coupon } : undefined)
  if (coupon) router.replace({ query })
}

// 在別的分頁登出或換人時，商品與收件人都不能留著上一位會員的
watch(memberId, () => {
  cart.value = null
  busy.value = false
  couponInput.value = ''
  couponMessage.value = ''
  Object.assign(receiver, emptyReceiver())
  load()
  prefillReceiver()
})

// 從綠界按上一頁回來時，瀏覽器會還原離開前的畫面，要重新讀購物車
function onPageShow(event) {
  if (!event.persisted) return
  checkingOut.value = false
  load()
  cartStore.refreshCartCount()
}

onMounted(() => {
  window.addEventListener('pageshow', onPageShow)
  openCart()
  prefillReceiver()
})
onBeforeUnmount(() => window.removeEventListener('pageshow', onPageShow))
</script>

<style scoped>
.big-icon {
  font-size: 4rem;
  color: #8fb8bf;
}
.item-info {
  flex-basis: 260px;
}
.item-actions {
  gap: 16px;
}
.line-total {
  min-width: 96px;
}
.disabled-item {
  opacity: 0.75;
  background: var(--pale);
}
.quantity-row {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  height: 42px;
}
.qty-btn {
  width: 42px;
  height: 42px;
  border-radius: var(--radius-sm);
  border: none;
  background: var(--main-color);
  color: #fff;
  font-size: 1.35rem;
  font-weight: 700;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.2s ease;
}
.qty-btn:hover:not(:disabled) {
  background: var(--main-color-dark);
}
.qty-btn:disabled {
  background: #b9cbcf;
  cursor: not-allowed;
}
.qty {
  width: 56px;
  line-height: 39px;
  text-align: center;
  border: 1px solid var(--field-line);
  border-radius: var(--radius-sm);
  font-weight: 700;
  font-size: 1.1rem;
  background: #fff;
}
.summary-row {
  display: flex;
  justify-content: space-between;
  gap: 12px;
  margin-bottom: 10px;
  font-size: 1.1rem;
}
.applied-coupon-box {
  background: rgba(40, 167, 69, 0.1);
  border: 2px solid rgba(40, 167, 69, 0.3);
  border-radius: var(--radius);
  padding: 12px 14px;
}
.free-shipping-hint {
  background: rgba(255, 224, 130, 0.2);
  border: 2px solid rgba(255, 193, 7, 0.4);
  border-radius: var(--radius);
  padding: 16px;
}
.free-shipping-hint .hint-text {
  color: #5d4037;
  font-weight: 600;
}
.free-shipping-hint .bi-truck {
  color: #d65a00;
  font-size: 1.2rem;
}
.amount-highlight-shipping {
  color: #c24e00;
  font-size: 1.15em;
}
.free-shipping-achieved {
  background: rgba(40, 167, 69, 0.12);
  border: 2px solid rgba(40, 167, 69, 0.4);
  border-radius: var(--radius);
  padding: 14px 16px;
  font-size: 0.95rem;
  color: #155724;
  text-align: center;
  font-weight: 600;
}
@media (min-width: 992px) {
  .summary-card {
    position: sticky;
    top: calc(var(--header-height) + 24px);
  }
}
@media (max-width: 576px) {
  .item-actions {
    gap: 8px;
    width: 100%;
  }
  .line-total {
    flex: 1;
    min-width: 0;
  }
  .free-shipping-hint {
    font-size: 0.9rem;
    padding: 12px;
  }
}
</style>
