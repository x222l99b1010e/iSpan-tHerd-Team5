<!-- 驗證信的連結打開的頁面 -->
<template>
  <AuthCard title="信箱驗證">
    <p v-if="busy" class="text-center text-muted mb-0">驗證中，請稍候…</p>
    <template v-else>
      <div :class="['alert', error ? 'alert-danger' : 'alert-success']" role="alert">
        {{ error || '信箱驗證完成，現在可以登入了。' }}
      </div>
      <router-link class="btn main-color-green" :to="{ name: 'userlogin' }">
        <span class="main-color-white-text">前往登入</span>
      </router-link>
    </template>
  </AuthCard>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import AuthCard from '@/components/modules/user/AuthCard.vue'
import { useMailLink } from '@/composables/useMailLink'
import { http, errorText } from '@/api/http'

const link = useMailLink()
const busy = ref(true)
const error = ref('')

onMounted(async () => {
  try {
    if (link) await http.post('/auth/confirm-email', link)
    else error.value = '這個連結不完整。請從信件裡重新按一次，或登入後重新寄送驗證信。'
  } catch (e) {
    error.value = errorText(e, '驗證沒有完成，請稍後再按一次信裡的連結')
  } finally {
    busy.value = false
  }
})
</script>
