<!-- 商品頁下方的分頁：說明、成分、屬性、評價 -->
<template>
  <div class="panel product-tabs">
    <ul class="nav nav-tabs" role="tablist">
      <li v-for="item in TABS" :key="item.key" class="nav-item" role="presentation">
        <button
          :id="`tab-${item.key}`"
          type="button"
          role="tab"
          class="nav-link"
          :class="{ active: tab === item.key }"
          :aria-selected="tab === item.key"
          :aria-controls="`panel-${item.key}`"
          @click="tab = item.key"
        >
          {{ item.label }}<template v-if="item.key === 'reviews'"> ({{ product.reviewCount }})</template>
        </button>
      </li>
    </ul>

    <div :id="`panel-${tab}`" class="tab-body p-4" role="tabpanel" :aria-labelledby="`tab-${tab}`">
      <template v-if="tab === 'description'">
        <h2 class="h4">商品說明</h2>
        <p class="mb-3">{{ product.shortDesc }}</p>
        <div class="full-desc">{{ product.fullDesc }}</div>
      </template>

      <template v-else-if="tab === 'ingredients'">
        <h2 class="h4 mb-3">成分資訊</h2>
        <div v-if="product.ingredients.length" class="table-container">
          <table class="table table-bordered align-middle text-center mb-0">
            <thead class="table-light">
              <tr>
                <th>成分名稱</th>
                <th>含量</th>
                <th>別名</th>
                <th>說明 / 備註</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="item in product.ingredients" :key="item.ingredientId">
                <td><strong>{{ item.ingredientName }}</strong></td>
                <td>{{ item.amount ? `${item.amount} ${item.unit ?? ''}` : '-' }}</td>
                <td>{{ item.alias || '-' }}</td>
                <td>{{ item.note || '-' }}</td>
              </tr>
            </tbody>
          </table>
        </div>
        <p v-else class="text-muted mb-0">暫無成分資訊</p>
      </template>

      <template v-else-if="tab === 'attributes'">
        <h2 class="h4 mb-3">商品屬性</h2>
        <table v-if="product.attributes.length" class="table table-bordered align-middle text-center">
          <thead class="table-light">
            <tr>
              <th>屬性名稱</th>
              <th>內容</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="item in product.attributes" :key="item.name">
              <td><strong>{{ item.name }}</strong></td>
              <td>{{ item.values.join('、') }}</td>
            </tr>
          </tbody>
        </table>
        <p v-else class="text-muted mb-0">暫無屬性資訊</p>
      </template>

      <ProductReviews v-else :product="product" @reviewed="$emit('reviewed')" />
    </div>
  </div>
</template>

<script setup>
import ProductReviews from './ProductReviews.vue'

const TABS = [
  { key: 'description', label: '商品描述' },
  { key: 'ingredients', label: '成分資訊' },
  { key: 'attributes', label: '商品屬性' },
  { key: 'reviews', label: '顧客評價' },
]

defineProps({ product: { type: Object, required: true } })
defineEmits(['reviewed'])
const tab = defineModel('tab', { type: String, default: 'description' })
</script>

<style scoped>
.product-tabs {
  overflow: hidden;
}
.nav-tabs {
  border-bottom: 2px solid var(--hair);
  padding: 0 20px;
}
.nav-link {
  border: none;
  border-bottom: 3px solid transparent;
  color: var(--bs-secondary-color);
  font-weight: 500;
  padding: 1rem 1.5rem;
  margin-bottom: -2px;
}
.nav-link:hover,
.nav-link.active {
  color: #b45309;
  background: transparent;
}
.nav-link.active {
  border-bottom-color: #f68b1e;
}
.tab-body {
  min-height: 300px;
}
.full-desc {
  white-space: pre-line;
}
.table-container {
  max-height: 400px;
  overflow: auto;
  border: 1px solid var(--hair);
  border-radius: var(--radius-sm);
}
.table-container thead th {
  position: sticky;
  top: 0;
  z-index: 2;
}
@media (max-width: 768px) {
  .nav-tabs {
    flex-wrap: nowrap;
    overflow-x: auto;
    overflow-y: hidden;
    padding: 0;
  }
  .nav-link {
    padding: 0.75rem 1rem;
    white-space: nowrap;
  }
}
</style>
