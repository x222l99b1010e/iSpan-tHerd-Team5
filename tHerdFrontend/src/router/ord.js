export default [
  {
    path: '/cart',
    name: 'Cart',
    component: () => import('@/pages/modules/ord/Cart.vue'),
    meta: { title: '購物車' },
  },
  {
    path: '/orders',
    name: 'orders',
    component: () => import('@/pages/modules/ord/Orders.vue'),
    meta: { title: '我的訂單', requiresAuth: true },
  },
]
