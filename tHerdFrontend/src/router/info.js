export default [
  {
    path: '/about',
    name: 'about',
    component: () => import('@/pages/info/AboutPage.vue'),
    meta: { title: '關於 tHerd' },
  },
  {
    path: '/info/terms-of-use',
    name: 'terms',
    component: () => import('@/pages/info/TermsOfUse.vue'),
    meta: { title: '條款和條件' },
  },
  {
    path: '/info/privacy',
    name: 'privacy',
    component: () => import('@/pages/info/PrivacyPolicy.vue'),
    meta: { title: '隱私政策' },
  },
]
