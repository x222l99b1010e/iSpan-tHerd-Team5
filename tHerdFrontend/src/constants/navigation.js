/** 主選單的商品分類，順序就是顯示順序。productTypeId 對應後台的商品分類，下一層分類由後端帶出 */
export const CATEGORIES = [
  { name: '補充劑', slug: 'supplements', productTypeId: 2785, icon: 'supplement.webp' },
  { name: '運動營養', slug: 'sports-nutrition', productTypeId: 1143, icon: 'sport.webp' },
  { name: '沐浴', slug: 'bath', productTypeId: 2786, icon: 'bath.webp' },
  { name: '美容美妝', slug: 'beauty', productTypeId: 1410, icon: 'makeup.webp' },
  { name: '食品百貨', slug: 'grocery', productTypeId: 1225, icon: 'food.webp' },
  { name: '健康家居', slug: 'healthy-home', productTypeId: 1160, icon: 'health.webp' },
  { name: '嬰童用品', slug: 'baby-kids', productTypeId: 1204, icon: 'baby.webp' },
  { name: '寵物用品', slug: 'pet-supplies', productTypeId: 1007, icon: 'pet.webp' },
].map((item) => ({ ...item, slug: `${item.slug}-${item.productTypeId}`, icon: `/homePageIcon/${item.icon}` }))

/** 分類頁的網址。slug 是「代碼-編號」，後端給的也是這種寫法；只有結尾的編號有作用，前面的字是給人看的 */
export const categoryLink = (slug) => ({ name: 'product-type-search', params: { slug } })

const badgeLink = (badge) => ({ name: 'product-main-search', query: { badge } })

export const QUICK_LINKS = [
  { name: '特惠', to: badgeLink('discount'), highlight: true },
  { name: '暢銷', to: { name: 'product-hot-rank' } },
  { name: '試用', to: badgeLink('try') },
  { name: '新產品', to: badgeLink('new') },
  { name: '優惠券', to: { name: 'mkt-coupons' } },
  { name: '健康中心', to: { name: 'cnt-home' } },
]
