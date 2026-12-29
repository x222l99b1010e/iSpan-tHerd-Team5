<!-- 設定密碼時即時顯示哪些規則已經符合 -->
<template>
  <ul class="password-hints">
    <li v-for="rule in PASSWORD_RULES" :key="rule.text" :class="{ ok: rule.test(value) }">
      <i :class="rule.test(value) ? 'bi bi-check-circle-fill' : 'bi bi-circle'" aria-hidden="true"></i>
      {{ rule.text }}<span class="visually-hidden">{{ rule.test(value) ? '，已符合' : '，還沒符合' }}</span>
    </li>
  </ul>
</template>

<script setup>
import { PASSWORD_RULES } from '@/utils/passwordRules'

defineProps({ value: { type: String, required: true } })
</script>

<style scoped>
.password-hints {
  display: flex;
  flex-wrap: wrap;
  gap: 2px 14px;
  margin: 6px 0 0;
  padding: 0;
  list-style: none;
  font-size: 12px;
  line-height: 1.6;
  color: var(--bs-secondary-color);
}
.password-hints .ok {
  color: #065f46;
}
</style>
