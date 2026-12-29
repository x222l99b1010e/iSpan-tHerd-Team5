<!-- 申請退換貨。能不能申請、可以選的原因與件數都由後端決定 -->
<template>
  <div ref="element" class="modal fade" tabindex="-1" aria-labelledby="returnFormTitle">
    <div class="modal-dialog modal-lg modal-dialog-scrollable">
      <div class="modal-content">
        <div class="modal-header head-amber">
          <h3 id="returnFormTitle" class="modal-title fw-bold fs-4"><i class="bi bi-arrow-return-left me-2"></i>申請退換貨</h3>
          <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="關閉"></button>
        </div>

        <div v-if="loadError" class="modal-body p-4">
          <div class="alert alert-danger mb-0">{{ loadError }}</div>
        </div>
        <div v-else-if="!form" class="modal-body text-center py-5">
          <div class="spinner-border main-color-green-text" role="status"><span class="visually-hidden">載入中</span></div>
        </div>

        <template v-else>
          <form id="returnForm" class="modal-body p-4 fs-5" novalidate @submit.prevent="submit">
            <div class="alert alert-info fs-6">
              訂單 <strong>{{ form.orderNo }}</strong>，可以申請到 {{ formatDate(form.lastDay) }}
            </div>

            <fieldset class="mb-4">
              <legend class="field-title">想要怎麼處理</legend>
              <div v-for="option in form.types" :key="option.value" class="form-check mb-2">
                <input :id="`type-${option.value}`" v-model="fields.type" class="form-check-input" type="radio" :value="option.value" />
                <label class="form-check-label" :for="`type-${option.value}`">
                  {{ option.text }}
                  <small class="d-block text-muted">{{ TYPE_HINTS[option.value] }}</small>
                </label>
              </div>
            </fieldset>

            <fieldset class="mb-4">
              <legend class="field-title">範圍</legend>
              <div class="d-flex flex-wrap gap-4">
                <div class="form-check">
                  <input id="scope-order" v-model="fields.scope" class="form-check-input" type="radio" value="order" :disabled="!form.canWholeOrder" />
                  <label class="form-check-label" for="scope-order">整筆訂單</label>
                </div>
                <div class="form-check">
                  <input id="scope-items" v-model="fields.scope" class="form-check-input" type="radio" value="items" />
                  <label class="form-check-label" for="scope-items">選擇商品</label>
                </div>
              </div>
              <small v-if="!form.canWholeOrder" class="text-muted">這張訂單之前退過一部分商品，只能選擇商品</small>

              <ul v-if="fields.scope === 'items'" class="list-group mt-3">
                <li v-for="item in form.items" :key="item.orderItemId" class="list-group-item d-flex flex-wrap align-items-center gap-3">
                  <div class="form-check flex-grow-1 mb-0 item-name">
                    <input :id="`item-${item.orderItemId}`" v-model="picks[item.orderItemId].checked" class="form-check-input" type="checkbox" :disabled="item.maxQty === 0" />
                    <label class="form-check-label fs-6" :for="`item-${item.orderItemId}`">
                      {{ item.productName }}
                      <small class="d-block text-muted"><template v-if="item.specName">{{ item.specName }}　</template>買了 {{ item.qty }} 件<template v-if="item.maxQty === 0">，已經退過了</template></small>
                    </label>
                  </div>
                  <div v-if="picks[item.orderItemId].checked" class="d-flex align-items-center gap-2 fs-6">
                    <input
                      v-model.number="picks[item.orderItemId].qty"
                      type="number"
                      class="form-control qty-input"
                      min="1"
                      :max="item.maxQty"
                      :aria-label="`${item.productName} 的件數`"
                    />
                    <span class="text-muted text-nowrap">件（最多 {{ item.maxQty }}）</span>
                  </div>
                </li>
              </ul>
            </fieldset>

            <div class="mb-4">
              <label class="field-title" for="returnReason">原因</label>
              <select id="returnReason" v-model="fields.reasonCode" class="form-select fs-5">
                <option value="" disabled>請選擇</option>
                <option v-for="option in reasons" :key="option.value" :value="option.value">{{ option.text }}</option>
              </select>
            </div>

            <div>
              <div class="d-flex justify-content-between align-items-end">
                <label class="field-title" for="returnNote">補充說明（可以不填）</label>
                <button v-if="isDev" type="button" class="btn btn-sm btn-outline-secondary mb-2" @click="fillExample">填入範例</button>
              </div>
              <textarea
                id="returnNote"
                v-model="fields.reasonText"
                class="form-control fs-5"
                rows="4"
                :maxlength="NOTE_MAX"
                placeholder="例如哪裡破損、少了什麼。寫得清楚，處理會比較快"
              ></textarea>
              <small class="text-muted d-block text-end">{{ fields.reasonText.length }} / {{ NOTE_MAX }}</small>
            </div>
          </form>

          <div class="modal-footer">
            <div v-if="submitError" class="alert alert-danger w-100 mb-2 py-2" role="alert">{{ submitError }}</div>
            <button type="button" class="btn btn-secondary px-4 py-2" data-bs-dismiss="modal">取消</button>
            <button type="submit" form="returnForm" class="btn submit-amber px-4 py-2" :disabled="sending">
              <span v-if="sending" class="spinner-border spinner-border-sm me-2"></span>
              <i v-else class="bi bi-send me-2"></i>送出申請
            </button>
          </div>
        </template>
      </div>
    </div>
  </div>
</template>

<script setup>
import { computed, reactive, ref, watch } from 'vue'
import { http, errorText } from '@/api/http'
import { useModal } from '@/composables/useModal'
import { formatDate } from '@/utils/dateFormat'
import { errorToast, success } from '@/utils/sweetalert'

const NOTE_MAX = 500
const TYPE_HINTS = {
  refund: '把商品退回來，款項退還給您',
  reship: '商品有少、寄錯或損壞，補寄同一項商品給您',
}
const isDev = import.meta.env.DEV

const emit = defineEmits(['created'])
const { element, show, hide } = useModal()

const form = ref(null)
const loadError = ref('')
const submitError = ref('')
const sending = ref(false)
const fields = reactive({ type: '', scope: '', reasonCode: '', reasonText: '' })
const picks = ref({})
let openedId = null

const reasons = computed(() => form.value?.reasons.filter((reason) => fields.type !== 'reship' || !reason.refundOnly) ?? [])
watch(reasons, (options) => {
  if (!options.some((option) => option.value === fields.reasonCode)) fields.reasonCode = ''
})

async function open(orderId) {
  openedId = orderId
  form.value = null
  loadError.value = ''
  submitError.value = ''
  show()
  try {
    const { data } = await http.get(`/ord/orders/${orderId}/return-form`)
    if (openedId !== orderId) return
    const loaded = data.data
    Object.assign(fields, { type: 'refund', scope: loaded.canWholeOrder ? 'order' : 'items', reasonCode: '', reasonText: '' })
    picks.value = Object.fromEntries(loaded.items.map((item) => [item.orderItemId, { checked: false, qty: item.maxQty }]))
    form.value = loaded
  } catch (err) {
    if (openedId === orderId) loadError.value = errorText(err, '讀取訂單失敗，請稍後再試')
  }
}
defineExpose({ open })

function pickedItems() {
  if (fields.scope !== 'items') return []
  return form.value.items
    .filter((item) => picks.value[item.orderItemId].checked)
    .map((item) => ({ ...item, picked: picks.value[item.orderItemId].qty }))
}

function findProblem(items) {
  if (fields.scope === 'items') {
    if (items.length === 0) return '請勾選要退換的商品'
    const wrong = items.find((item) => !Number.isInteger(item.picked) || item.picked < 1 || item.picked > item.maxQty)
    if (wrong) return `「${wrong.productName}」的件數請填 1 到 ${wrong.maxQty}`
  }
  return fields.reasonCode ? '' : '請選擇原因'
}

async function submit() {
  if (sending.value) return
  const items = pickedItems()
  submitError.value = findProblem(items)
  if (submitError.value) return

  // 等回應時可能關掉視窗，改開另一張訂單
  const orderId = openedId
  sending.value = true
  try {
    const { data } = await http.post('/ord/orders/returns', {
      ...fields,
      orderId,
      items: items.map((item) => ({ orderItemId: item.orderItemId, qty: item.picked })),
    })
    if (openedId === orderId) hide()
    emit('created')
    success(`申請單號 ${data.data}，審核結果會顯示在「退換貨申請」`, '已送出申請')
  } catch (err) {
    const message = errorText(err, '送出失敗，請稍後再試')
    if (openedId === orderId) submitError.value = message
    else errorToast(`剛才的退換貨申請沒有送出：${message}`)
  } finally {
    sending.value = false
  }
}

function fillExample() {
  fields.reasonCode = 'broken'
  fields.reasonText = '收到時外包裝破損，裡面的瓶身也有裂痕。'
}
</script>

<style scoped>
.head-amber {
  background-color: rgb(255, 193, 7);
  border-bottom: 2px solid rgb(255, 171, 0);
}
.field-title {
  display: block;
  margin-bottom: 0.5rem;
  font-size: 1.25rem;
  font-weight: 700;
}
.item-name {
  flex-basis: 260px;
}
.qty-input {
  width: 80px;
  text-align: center;
}
.submit-amber {
  background-color: rgb(255, 193, 7);
  color: #000;
  font-weight: 600;
}
.submit-amber:hover:not(:disabled) {
  background-color: rgb(255, 171, 0);
}
</style>
