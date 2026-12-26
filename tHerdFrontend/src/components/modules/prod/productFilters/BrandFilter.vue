<template>
  <fieldset class="mb-4 small">
    <legend class="fs-6 fw-bold">品牌<span v-if="selected.length" class="fw-normal text-muted">（已選 {{ selected.length }} 個）</span></legend>

    <input v-model="keyword" type="search" class="form-control form-control-sm mb-2" placeholder="搜尋品牌..." aria-label="搜尋品牌" @keydown.enter.prevent />

    <div v-if="failed" class="text-danger">
      讀不到品牌
      <button type="button" class="btn btn-sm btn-primary ms-2" @click="load">重新載入</button>
    </div>
    <div v-else class="border rounded p-2">
      <div v-if="shown.length" class="form-check mb-1 border-bottom pb-1">
        <input
          id="brand-all"
          class="form-check-input"
          type="checkbox"
          :checked="shownSelected === shown.length"
          :indeterminate.prop="shownSelected > 0 && shownSelected < shown.length"
          @change="toggleShown($event.target.checked)"
        />
        <label class="form-check-label fw-bold" for="brand-all">{{ keyword.trim() ? '全選搜尋到的品牌' : '全選' }}</label>
      </div>
      <div v-for="brand in listed" :key="brand.brandId" class="form-check">
        <input :id="`brand-${brand.brandId}`" v-model="selected" class="form-check-input" type="checkbox" :value="brand.brandId" />
        <label class="form-check-label" :for="`brand-${brand.brandId}`">{{ brand.brandName }}</label>
      </div>
      <button v-if="listed.length < shown.length" type="button" class="btn btn-outline-primary btn-sm mt-2" @click="expanded = true">顯示全部 {{ shown.length }} 個品牌</button>
      <button v-else-if="expanded && !keyword.trim()" type="button" class="btn btn-outline-primary btn-sm mt-2" @click="expanded = false">收合</button>
      <div v-if="!shown.length" class="text-muted text-center py-2">{{ loading ? '載入中…' : '沒有符合的品牌' }}</div>
    </div>
  </fieldset>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue'
import { getBrands } from '@/api/modules/prod/products'

/** 勾選的品牌編號。搜尋只影響列出哪些品牌，已經勾選的會留著 */
const selected = defineModel({ type: Array, required: true })

const brands = ref([])
const loading = ref(false)
const failed = ref(false)
const keyword = ref('')

async function load() {
  loading.value = true
  failed.value = false
  try {
    brands.value = await getBrands()
  } catch {
    failed.value = true
  } finally {
    loading.value = false
  }
}
onMounted(load)

const shown = computed(() => {
  const text = keyword.value.trim().toLowerCase()
  return text ? brands.value.filter((brand) => brand.brandName.toLowerCase().includes(text)) : brands.value
})
/** 沒有搜尋時先列前幾個，已經勾選的一定會列出來 */
const FIRST = 8
const expanded = ref(false)
const listed = computed(() => (expanded.value || keyword.value.trim() ? shown.value : shown.value.filter((brand, i) => i < FIRST || selected.value.includes(brand.brandId))))
const shownSelected = computed(() => shown.value.filter((brand) => selected.value.includes(brand.brandId)).length)

function toggleShown(on) {
  const ids = shown.value.map((brand) => brand.brandId)
  const others = selected.value.filter((id) => !ids.includes(id))
  selected.value = on ? [...others, ...ids] : others
}
</script>
