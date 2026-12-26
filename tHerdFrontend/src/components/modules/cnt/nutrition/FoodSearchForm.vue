<!-- 深色底上的食材查詢，送出後到單項食材分析 -->
<template>
  <form class="d-flex gap-2" role="search" @submit.prevent="search">
    <input v-model="keyword" type="search" class="form-control" placeholder="例如：芭樂、鮭魚、豆腐" aria-label="食材名稱" maxlength="100" />
    <button class="btn btn-glow px-4 text-nowrap">查詢</button>
  </form>
</template>

<script setup>
import { ref } from 'vue'
import { useRouter } from 'vue-router'

const router = useRouter()
const keyword = ref('')
const search = () => router.push({ name: 'cnt-nutrition', query: { q: keyword.value.trim() || undefined } })
</script>

<style scoped>
.form-control {
  height: 46px;
  color: #fff;
  background: rgba(1, 40, 48, 0.45);
  border-color: #5fa7b1;
}
.form-control::placeholder {
  color: #a5cdd3;
}
</style>
