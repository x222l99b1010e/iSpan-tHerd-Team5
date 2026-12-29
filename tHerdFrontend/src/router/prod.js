const search = () => import('@/pages/modules/prod/ProductMainSearch.vue')

export default [
  // 舊的網址
  { path: '/prod/search', redirect: { name: 'product-main-search' } },
  { path: '/prod/product/:id', redirect: ({ params }) => ({ name: 'product-detail', params }) },
  {
    path: '/prod/products/search',
    name: 'product-main-search',
    component: search,
    // 廣告裡還有舊的暢銷連結
    beforeEnter: ({ query }) => (query.other === 'Hot' ? { name: 'product-hot-rank' } : true),
    meta: { title: '商品搜尋' },
  },
  {
    path: '/prod/products/hot',
    name: 'product-hot-rank',
    component: () => import('@/pages/modules/prod/ProductHotRank.vue'),
    meta: { title: '暢銷排行' },
  },
  {
    path: '/prod/products/:id(\\d+)',
    name: 'product-detail',
    component: () => import('@/pages/modules/prod/ProductDetail.vue'),
    meta: { title: '商品' },
  },
  // 只有結尾的分類編號有作用，例如 /products/supplements-2785；沒有編號的是找不到頁面
  {
    path: '/products/:slug([^/]*\\d)',
    name: 'product-type-search',
    component: search,
    meta: { title: '商品分類' },
  },
]
