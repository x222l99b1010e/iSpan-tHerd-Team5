<!-- 選要比較的營養素：v-model 是營養素編號的陣列 -->
<template>
  <section class="picker p-4 rounded-3 bg-white">
    <div class="d-flex flex-wrap align-items-center justify-content-between gap-3 mb-3">
      <h2 class="h4 main-color-green-text mb-0">選擇要比較的營養素</h2>
      <div v-if="hasCommon" class="form-check form-switch mb-0">
        <input :id="switchId" v-model="showAll" class="form-check-input" type="checkbox" role="switch" />
        <label class="form-check-label" :for="switchId">顯示全部營養素（關閉時只列常見的）</label>
      </div>
    </div>
    <div class="d-flex flex-wrap gap-2 mb-3">
      <input v-model.trim="keyword" type="search" class="form-control form-control-sm search" placeholder="搜尋營養素" aria-label="搜尋營養素" />
      <button type="button" class="btn btn-sm btn-outline-primary" @click="toggleAll">
        <i class="bi" :class="allOpen ? 'bi-arrows-collapse' : 'bi-arrows-expand'"></i> {{ allOpen ? '全部收合' : '全部展開' }}
      </button>
      <button type="button" class="btn btn-sm btn-outline-primary" :disabled="!canPickMore" @click="pickShown"><i class="bi bi-check2-all"></i> 勾選列出的</button>
      <button type="button" class="btn btn-sm btn-outline-secondary" :disabled="!picked.length" @click="picked = []"><i class="bi bi-x-lg"></i> 清空勾選</button>
    </div>

    <p v-if="errorMessage" class="text-center py-3 mb-0">
      <span class="text-danger me-2">{{ errorMessage }}</span>
      <button type="button" class="btn btn-sm main-color-green" @click="load">重試</button>
    </p>
    <p v-else-if="!groups.length" class="text-center text-muted py-3 mb-0">{{ analytes ? '找不到符合的營養素' : '載入中…' }}</p>
    <div v-for="group in groups" v-else :key="group.name" class="mb-3">
      <button
        type="button"
        class="btn w-100 text-start d-flex align-items-center gap-2 group-button"
        :style="{ '--group-color': colorOf(group.name) }"
        :aria-expanded="isOpen(group.name)"
        @click="toggle(group.name)"
      >
        <span class="dot rounded-circle"></span>
        <span class="fw-semibold">{{ group.name }}</span>
        <span v-if="countIn(group)" class="badge rounded-pill count">已勾 {{ countIn(group) }}</span>
        <i class="bi ms-auto" :class="isOpen(group.name) ? 'bi-chevron-down' : 'bi-chevron-right'"></i>
      </button>
      <div v-if="isOpen(group.name)" class="d-flex flex-wrap gap-2 mt-2">
        <label v-for="analyte in group.items" :key="analyte.analyteId" class="item border rounded-pill px-3 py-1" :class="{ picked: picked.includes(analyte.analyteId) }">
          <input v-model="picked" type="checkbox" class="form-check-input me-1" :value="analyte.analyteId" :disabled="picked.length >= max && !picked.includes(analyte.analyteId)" />
          {{ analyte.name }}
          <small class="text-muted">{{ analyte.unit ?? '比值' }}</small>
        </label>
      </div>
    </div>
    <p class="small text-muted mb-0">已勾選 {{ picked.length }} / {{ max }} 種。單位不同的營養素會分成不同的圖，建議選 5 到 10 種。</p>
  </section>
</template>

<script setup>
import { computed, ref, useId } from 'vue'
import { errorText } from '@/api/http'
import { getAnalytes } from '@/api/modules/cnt/nutrition'
import { groupBy } from '@/utils/nutrition'

const COLORS = ['#007083', '#005bbb', '#b35c00', '#9a3fa8', '#5f6b6d']
const OPEN_BY_DEFAULT = ['一般成分', '礦物質', '維生素B群 & C', '維生素E']

const picked = defineModel({ type: Array, required: true })
const props = defineProps({ max: { type: Number, required: true } })
const switchId = useId()

const analytes = ref(null)
const errorMessage = ref('')
async function load() {
  errorMessage.value = ''
  try {
    analytes.value = await getAnalytes()
  } catch (error) {
    errorMessage.value = errorText(error, '營養素讀取失敗')
  }
}
load()

const showAll = ref(false)
const keyword = ref('')
/** 後台沒有標記任何常用的營養素時，全部列出來 */
const hasCommon = computed(() => (analytes.value ?? []).some((analyte) => analyte.isCommon))
/** 已經勾選的一定列出來，才能取消 */
const shown = computed(() => {
  const text = keyword.value.toLowerCase()
  return (analytes.value ?? []).filter((analyte) =>
    text ? `${analyte.name} ${analyte.category}`.toLowerCase().includes(text) : showAll.value || !hasCommon.value || analyte.isCommon || picked.value.includes(analyte.analyteId),
  )
})
const groups = computed(() => Array.from(groupBy(shown.value, (analyte) => analyte.category), ([name, items]) => ({ name, items })))
const allNames = computed(() => [...new Set((analytes.value ?? []).map((analyte) => analyte.category))])
const colorOf = (name) => COLORS[allNames.value.indexOf(name) % COLORS.length]
const countIn = (group) => group.items.filter((analyte) => picked.value.includes(analyte.analyteId)).length

const openGroups = ref(OPEN_BY_DEFAULT)
/** 搜尋時一律展開，才看得到找到的營養素 */
const isOpen = (name) => keyword.value !== '' || openGroups.value.includes(name)
const allOpen = computed(() => groups.value.every((group) => isOpen(group.name)))
const toggle = (name) => (openGroups.value = openGroups.value.includes(name) ? openGroups.value.filter((open) => open !== name) : [...openGroups.value, name])
const toggleAll = () => (openGroups.value = allOpen.value ? [] : allNames.value)

const canPickMore = computed(() => picked.value.length < props.max && shown.value.some((analyte) => !picked.value.includes(analyte.analyteId)))
const pickShown = () => (picked.value = [...new Set([...picked.value, ...shown.value.map((analyte) => analyte.analyteId)])].slice(0, props.max))
</script>

<style scoped>
.picker {
  border: 1px solid #b0d5d5;
}
.search {
  max-width: 260px;
}
.group-button,
.group-button:hover {
  color: color-mix(in srgb, var(--group-color) 65%, #000);
}
.group-button {
  background: color-mix(in srgb, var(--group-color) 8%, #fff);
}
.group-button:hover {
  background: color-mix(in srgb, var(--group-color) 15%, #fff);
}
.dot {
  width: 10px;
  height: 10px;
  background: var(--group-color);
}
.count {
  background: var(--group-color);
}
.item {
  cursor: pointer;
  background: #fff;
  transition:
    background 0.2s ease,
    border-color 0.2s ease;
}
.item:hover {
  border-color: var(--main-color) !important;
}
.item .form-check-input:not(:checked) {
  border-color: #7fa9ae;
}
.item.picked {
  background: #e3f3f3;
  border-color: var(--main-color) !important;
}
</style>
