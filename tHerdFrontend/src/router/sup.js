export default [
  {
    path: '/sup/logistics-info',
    name: 'SupLogisticsInfo',
    component: () => import('@/pages/modules/sup/LogisticsInfo.vue'),
    meta: { title: '配送資訊' },
  },
  {
    path: '/brands',
    name: 'SupBrandsAZ',
    component: () => import('@/pages/modules/sup/BrandsAZ.vue'),
    meta: { title: '品牌 A–Z' },
  },
  // 前面的品牌名稱可有可無，例如 /brands/1001、/brands/allmax-1001
  {
    path: '/brands/:slug(.*-)?:brandId(\\d+)',
    name: 'SupBrandDetail',
    component: () => import('@/pages/modules/sup/BrandDetail.vue'),
    meta: { title: '品牌' },
  },
]
