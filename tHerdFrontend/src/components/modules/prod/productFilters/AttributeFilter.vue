<!-- 依商品屬性（功效、形式…）篩選，一個屬性一個可收合的區塊 -->
<template>
  <hr v-if="attributes.length || failed" />
  <div v-if="failed" class="text-danger small">
    讀不到商品屬性
    <button type="button" class="btn btn-sm btn-primary ms-2" @click="load">重新載入</button>
  </div>
  <div v-for="attribute in attributes" :key="attribute.attributeId" class="border rounded mb-2 overflow-hidden">
    <button
      type="button"
      class="attribute-title p-2 fw-bold w-100 border-0 d-flex justify-content-between align-items-center"
      :aria-expanded="isOpen(attribute.attributeId)"
      @click="toggleOpen(attribute.attributeId)"
    >
      {{ attribute.attributeName }}
      <i class="bi" :class="isOpen(attribute.attributeId) ? 'bi-chevron-up' : 'bi-chevron-down'"></i>
    </button>
    <div v-if="isOpen(attribute.attributeId)" class="p-2 d-flex flex-wrap gap-2">
      <button
        v-for="option in attribute.options"
        :key="option.attributeOptionId"
        type="button"
        class="btn btn-sm"
        :class="namesOf(attribute.attributeId).includes(option.optionName) ? 'btn-primary' : 'btn-outline-secondary'"
        :aria-pressed="namesOf(attribute.attributeId).includes(option.optionName)"
        @click="toggleOption(attribute.attributeId, option.optionName)"
      >
        {{ option.optionName }}
      </button>
    </div>
  </div>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import { getAttributes } from '@/api/modules/prod/products'

/** [{ attributeId, valueNames }]，沒有選項的屬性不留在清單裡 */
const selected = defineModel({ type: Array, required: true })

const attributes = ref([])
const failed = ref(false)
async function load() {
  failed.value = false
  try {
    attributes.value = await getAttributes()
  } catch {
    failed.value = true
  }
}
onMounted(load)

// 已經選了選項的屬性一開始就展開
const openIds = ref(selected.value.map((item) => item.attributeId))
const isOpen = (id) => openIds.value.includes(id)
const toggleOpen = (id) => (openIds.value = isOpen(id) ? openIds.value.filter((x) => x !== id) : [...openIds.value, id])

const namesOf = (attributeId) => selected.value.find((item) => item.attributeId === attributeId)?.valueNames ?? []
function toggleOption(attributeId, name) {
  const names = namesOf(attributeId)
  const valueNames = names.includes(name) ? names.filter((x) => x !== name) : [...names, name]
  const others = selected.value.filter((item) => item.attributeId !== attributeId)
  selected.value = valueNames.length ? [...others, { attributeId, valueNames }] : others
}
</script>

<style scoped>
.attribute-title {
  color: var(--ink);
  background: var(--soft);
}
.attribute-title:hover {
  background: var(--button-tint);
}
</style>
