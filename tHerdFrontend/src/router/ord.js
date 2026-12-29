export default [
  {
    path: '/cart',
    name: 'Cart',
    component: () => import('@/pages/modules/ord/Cart.vue'),
    meta: { title: '購物車', noindex: true },
  },
  {
    path: '/orders',
    name: 'orders',
    component: () => import('@/pages/modules/ord/Orders.vue'),
    meta: { title: '我的訂單', requiresAuth: true },
  },
  {
    // 在綠界按「返回商店」回來的網址，寫在後端的 ECPay:Payment:ReturnUrl
    path: '/order/complete',
    redirect: { name: 'orders', query: { from: 'ecpay' } },
  },
]
