<!-- 配送資訊與運費試算，用網址的 ?tab=info、?tab=fee 切換 -->
<template>
  <div class="container shipping">
    <h1 class="h2 fw-bold text-center main-color-green-text">配送與運費</h1>
    <ul class="nav nav-pills justify-content-center my-4">
      <li v-for="item in TABS" :key="item.key" class="nav-item">
        <router-link :to="{ query: { tab: item.key } }" replace class="nav-link" :class="{ active: tab === item.key }" :aria-current="tab === item.key ? 'page' : null">
          {{ item.text }}
        </router-link>
      </li>
    </ul>

    <div v-if="error" class="alert alert-danger d-flex justify-content-between align-items-center" role="alert">
      {{ error }}
      <button type="button" class="btn btn-sm btn-outline-danger" @click="load">重新載入</button>
    </div>
    <div v-else-if="!info" class="text-center text-muted py-5">載入中…</div>

    <template v-else>
      <div class="alert free-shipping"><i class="bi bi-truck me-2"></i>商品小計滿 {{ formatPrice(info.freeShippingThreshold) }} 免運費。</div>

      <template v-if="tab === 'info'">
        <section v-for="option in info.options" :key="option.logisticsId" class="panel">
          <h2 class="h5 fw-bold">{{ nameOf(option) }}</h2>
          <table class="table table-sm mb-0">
            <thead>
              <tr>
                <th>包裹重量</th>
                <th class="text-end">運費</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="rate in option.rates" :key="rate.weightMin">
                <td>{{ rate.weightMax == null ? `${rate.weightMin} 公斤以上` : `${rate.weightMin}～${rate.weightMax} 公斤` }}</td>
                <td class="text-end">{{ rate.fee == null ? '不能寄送' : formatPrice(rate.fee) }}</td>
              </tr>
            </tbody>
          </table>
        </section>
        <section class="panel">
          <h2 class="h5 fw-bold">注意事項</h2>
          <ul class="mb-0">
            <li>一般宅配約 1～3 個工作天送達，不含例假日；偏遠地區、離島與天候不佳時會再晚一些。</li>
            <li>
              訂單成立後不能更改配送方式。還沒付款的話，直接重新下單就好；已經付款、還沒出貨時，請填<router-link :to="{ name: 'TicketCreate' }">客服表單</router-link>，由客服取消後再重新下單。
            </li>
            <li>請確認收件人的姓名、電話與地址，寫錯可能會被退件。</li>
          </ul>
        </section>
      </template>

      <section v-else class="panel">
        <div class="row g-3">
          <div class="col-md-6">
            <label class="form-label" for="shipping-method">配送方式</label>
            <select id="shipping-method" v-model="selected" class="form-select">
              <option v-for="option in info.options" :key="option.logisticsId" :value="option">{{ nameOf(option) }}</option>
            </select>
          </div>
          <div class="col-md-6">
            <label class="form-label" for="shipping-weight">包裹重量（公斤）</label>
            <input id="shipping-weight" v-model.number="weight" type="number" class="form-control" min="0.01" step="0.01" placeholder="例如 2.5" />
          </div>
        </div>
        <p class="result" aria-live="polite">
          <template v-if="fee != null">運費 <strong>{{ formatPrice(fee) }}</strong></template>
          <span v-else class="text-muted">{{ weight > 0 ? '這種配送方式不能寄這個重量的包裹' : '輸入重量就會算出運費' }}</span>
        </p>
        <p class="text-muted small mb-0">結帳時會用購物車裡商品的重量計算，不用自己填。</p>
      </section>
    </template>
  </div>
</template>

<script setup>
import { computed, ref } from 'vue'
import { useRoute } from 'vue-router'
import { errorText } from '@/api/http'
import { getShippingInfo } from '@/api/modules/sup/logistics'
import { formatPrice } from '@/utils/productUtils'

const TABS = [
  { key: 'info', text: '配送資訊' },
  { key: 'fee', text: '運費計算' },
]
const route = useRoute()
const tab = computed(() => (route.query.tab === 'fee' ? 'fee' : 'info'))

const info = ref(null)
const error = ref('')
const selected = ref(null)
const weight = ref(null)

async function load() {
  error.value = ''
  try {
    info.value = await getShippingInfo()
    selected.value = info.value.options[0]
  } catch (e) {
    error.value = errorText(e, '配送資訊讀取失敗')
  }
}
load()

const nameOf = (option) => `${option.logisticsName}（${option.shippingMethod}）`

/** 和結帳一樣，取裝得下的最小一級；各級之間有空隙（例如 5～5.1 公斤），所以不看下限。那一級停用時沒有運費，就是不能寄 */
const fee = computed(() => {
  if (!selected.value || !(weight.value > 0)) return null
  const limitOf = (rate) => rate.weightMax ?? Infinity
  const fits = selected.value.rates.filter((rate) => weight.value <= limitOf(rate))
  return fits.sort((a, b) => limitOf(a) - limitOf(b))[0]?.fee ?? null
})
</script>

<style scoped>
.shipping {
  max-width: 800px;
}
.nav-link {
  color: var(--main-color);
}
.nav-link.active {
  color: #fff;
  background: var(--main-color);
}
.free-shipping {
  color: #055160;
  background: #e6f4f6;
  border: 1px solid #b6dde3;
}
.panel {
  padding: 1.25rem;
  margin-bottom: 1rem;
  background: #fff;
  border: 1px solid #b6dde3;
  border-radius: 0.5rem;
}
.result {
  margin: 1.25rem 0 0.5rem;
  font-size: 1.15rem;
}
.result strong {
  font-size: 1.5rem;
  color: var(--main-color);
}
</style>
