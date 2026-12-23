export default [
  {
    path: '/cs/faq',
    name: 'FaqSearch',
    component: () => import('@/pages/modules/cs/FaqSearch.vue'),
    meta: { title: '常見問題' },
  },
  {
    path: '/cs/ticket',
    name: 'TicketCreate',
    component: () => import('@/pages/modules/cs/TicketCreate.vue'),
    meta: { title: '客服表單' },
  },
  {
    path: '/cs/tickets',
    name: 'TicketList',
    component: () => import('@/pages/modules/cs/TicketList.vue'),
    meta: { title: '客服紀錄', requiresAuth: true },
  },
  {
    path: '/cs/tickets/:id(\\d+)',
    name: 'TicketDetail',
    component: () => import('@/pages/modules/cs/TicketDetail.vue'),
    props: (route) => ({ id: Number(route.params.id) }),
    meta: { title: '客服紀錄', requiresAuth: true },
  },
  {
    path: '/cs/chat',
    name: 'CsChat',
    component: () => import('@/pages/modules/cs/CsChat.vue'),
    meta: { title: '智能客服' },
  },
  {
    path: '/cs/live-chat',
    name: 'LiveChat',
    component: () => import('@/pages/modules/cs/LiveChat.vue'),
    meta: { title: '即時客服' },
  },
  {
    path: '/return-policy',
    name: 'ReturnPolicy',
    component: () => import('@/pages/modules/cs/ReturnPolicy.vue'),
    meta: { title: '退貨政策' },
  },
]
