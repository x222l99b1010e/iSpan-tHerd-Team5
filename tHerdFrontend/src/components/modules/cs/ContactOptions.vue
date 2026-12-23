<!-- 找客服的三種方式 -->
<template>
  <div class="row g-3 justify-content-center">
    <div v-for="option in options" :key="option.name" class="col-12 col-md-4">
      <router-link :to="{ name: option.name }" class="option card h-100 text-center text-decoration-none shadow-sm p-3">
        <i class="bi fs-2 main-color-green-text" :class="option.icon" aria-hidden="true"></i>
        <span class="fw-bold main-color-green-text">{{ option.title }}</span>
        <small class="text-muted">{{ option.text }}</small>
      </router-link>
    </div>
  </div>
</template>

<script setup>
import { computed } from 'vue'

const props = defineProps({
  /** 目前就在這一頁的不用再列 */
  except: { type: String, default: '' },
})

const OPTIONS = [
  { name: 'CsChat', title: '智能客服', text: '用一句話問，馬上從常見問題找答案', icon: 'bi-robot' },
  { name: 'LiveChat', title: '即時客服', text: '客服人員在線上時直接對話', icon: 'bi-chat-dots' },
  { name: 'TicketCreate', title: '客服表單', text: '寫下問題，回覆寄到您的信箱', icon: 'bi-envelope' },
]
const options = computed(() => OPTIONS.filter((option) => option.name !== props.except))
</script>

<style scoped>
.option {
  border-radius: 1rem;
  transition: transform 0.12s ease;
}
.option:hover {
  transform: translateY(-2px);
}
</style>
