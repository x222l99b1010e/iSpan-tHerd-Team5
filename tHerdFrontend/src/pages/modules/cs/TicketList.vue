<template>
  <AccountLayout title="客服紀錄">
    <div class="d-flex flex-wrap justify-content-between align-items-center gap-3 mb-3">
      <h2 class="h4 fw-bold mb-0">客服紀錄</h2>
      <router-link :to="{ name: 'TicketCreate' }" class="btn btn-sm btn-primary">填客服表單</router-link>
    </div>

    <div v-if="errorText" class="alert alert-danger d-flex justify-content-between align-items-center" role="alert">
      {{ errorText }}
      <button type="button" class="btn btn-sm btn-outline-danger" @click="reload">再試一次</button>
    </div>
    <p v-else-if="!paged.items.length" class="text-center text-muted py-5">{{ loading ? '載入中…' : '還沒有客服紀錄。登入後送出的客服表單會列在這裡。' }}</p>

    <div v-else class="d-grid gap-3" data-paged-list :class="{ 'opacity-50': loading }">
      <router-link v-for="ticket in paged.items" :key="ticket.ticketId" :to="{ name: 'TicketDetail', params: { id: ticket.ticketId } }" class="card panel-link text-body p-3">
        <div class="d-flex justify-content-between align-items-start gap-3">
          <span class="fw-bold text-break">{{ ticket.subject }}</span>
          <span class="badge" :class="ticketBadge(ticket.statusCode)">{{ ticket.status }}</span>
        </div>
        <small class="text-muted my-1">{{ formatDateTime(ticket.createdDate) }}　{{ ticket.categoryName }}</small>
        <span v-if="ticket.lastMessage" class="line-clamp-2 small">{{ ticket.isLastFromStaff ? '客服：' : '' }}{{ ticket.lastMessage }}</span>
      </router-link>
    </div>
    <PagerBar v-if="!errorText" :page="paged.page" :page-size="paged.pageSize" :total="paged.total" :disabled="loading" @change="go({ page: $event })" />
  </AccountLayout>
</template>

<script setup>
import AccountLayout from '@/components/account/AccountLayout.vue'
import PagerBar from '@/components/ui/PagerBar.vue'
import { useRoutedList } from '@/composables/useRoutedList'
import { formatDateTime } from '@/utils/dateFormat'
import { ticketBadge } from '@/utils/ticketStatus'

const { paged, loading, errorText, reload, go } = useRoutedList('/cs/tickets', undefined, '客服紀錄讀取失敗')
</script>
