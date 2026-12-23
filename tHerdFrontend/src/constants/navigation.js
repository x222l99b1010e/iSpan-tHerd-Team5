/** 主選單的商品分類，順序就是顯示順序。productTypeId 對應後台的商品分類，下一層分類由後端帶出 */
export const CATEGORIES = [
  { name: '補充劑', slug: 'supplements', productTypeId: 2785, icon: 'supplement.png' },
  { name: '運動營養', slug: 'sports-nutrition', productTypeId: 1143, icon: 'sport.png' },
  { name: '沐浴', slug: 'bath', productTypeId: 2786, icon: 'bath.png' },
  { name: '美容美妝', slug: 'beauty', productTypeId: 1410, icon: 'makeup.png' },
  { name: '食品百貨', slug: 'grocery', productTypeId: 1225, icon: 'food.png' },
  { name: '健康家居', slug: 'healthy-home', productTypeId: 1160, icon: 'health.png' },
  { name: '嬰童用品', slug: 'baby-kids', productTypeId: 1204, icon: 'baby.png' },
  { name: '寵物用品', slug: 'pet-supplies', productTypeId: 1007, icon: 'pet.png' },
].map((item) => ({ ...item, icon: `/homePageIcon/${item.icon}` }))

/** 分類頁的網址，只有結尾的編號有作用，前面的字是給人看的 */
export const categoryLink = (slug, productTypeId) => ({
  name: 'product-type-search',
  params: { slug: slug ? `${slug.toLowerCase()}-${productTypeId}` : String(productTypeId) },
})

const badgeLink = (badge) => ({ name: 'product-main-search', query: { badge } })

export const QUICK_LINKS = [
  { name: '特惠', to: badgeLink('discount'), highlight: true },
  { name: '暢銷', to: { name: 'product-hot-rank' } },
  { name: '試用', to: badgeLink('try') },
  { name: '新產品', to: badgeLink('new') },
  { name: '優惠券', to: { name: 'mkt-coupons' } },
  { name: '健康中心', to: { name: 'cnt-home' } },
]
