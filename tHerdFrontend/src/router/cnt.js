const numericId = ({ params }) => ({ id: Number(params.id) })

export default [
  {
    path: '/cnt',
    component: () => import('@/components/modules/cnt/CntLayout.vue'),
    children: [
      {
        path: '',
        name: 'cnt-home',
        component: () => import('@/pages/modules/cnt/CntHome.vue'),
        meta: { title: '健康中心' },
      },
      {
        path: 'articles',
        name: 'cnt-articles',
        component: () => import('@/pages/modules/cnt/ArticleList.vue'),
        meta: { title: '健康文章' },
      },
      {
        path: 'article/:id(\\d+)',
        name: 'cnt-article-detail',
        component: () => import('@/pages/modules/cnt/ArticleDetail.vue'),
        props: numericId,
        meta: { title: '健康文章' },
      },
      {
        path: 'my-articles',
        name: 'cnt-my-articles',
        component: () => import('@/pages/modules/cnt/MyPurchasedArticles.vue'),
        meta: { title: '我買過的文章', requiresAuth: true },
      },
      {
        path: 'nutrition',
        name: 'cnt-nutrition',
        component: () => import('@/pages/modules/cnt/NutritionList.vue'),
        meta: { title: '單項食材分析' },
      },
      {
        path: 'nutrition/compare',
        name: 'cnt-nutrition-compare',
        component: () => import('@/pages/modules/cnt/NutritionCompare.vue'),
        meta: { title: '多項食材比較', keepScroll: true }, // 按下比較後由頁面自己捲到結果
      },
      {
        path: 'nutrition/:id(\\d+)',
        name: 'cnt-nutrition-detail',
        component: () => import('@/pages/modules/cnt/NutritionDetail.vue'),
        props: numericId,
        meta: { title: '營養成分' },
      },
      {
        path: 'tag/:tagId(\\d+)/products',
        name: 'cnt-tag-products',
        component: () => import('@/pages/modules/cnt/TagProductList.vue'),
        props: ({ params }) => ({ tagId: Number(params.tagId) }),
        meta: { title: '相關商品' },
      },
    ],
  },
]
