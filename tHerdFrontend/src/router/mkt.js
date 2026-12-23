export default [
  {
    path: '/mkt/coupons',
    name: 'mkt-coupons',
    component: () => import('@/pages/modules/mkt/CouponPage.vue'),
    meta: { title: '會員優惠券', requiresAuth: true },
  },
  {
    path: '/mkt/game',
    name: 'mkt-game',
    component: () => import('@/pages/modules/mkt/Game.vue'),
    meta: { title: '翻牌記憶遊戲', requiresAuth: true },
  },
]
