// 最近看過的商品，只存在這個瀏覽器
const KEY = 'recently_viewed_products'
const MAX_ITEMS = 10

/** 清單有變時在 window 上觸發，商品頁的「最近瀏覽」會重讀 */
export const RECENTLY_VIEWED_CHANGED = 'recently-viewed-updated'

export function readRecentlyViewed() {
  try {
    const list = JSON.parse(localStorage.getItem(KEY))
    return Array.isArray(list) ? list : []
  } catch {
    return []
  }
}

function save(list) {
  localStorage.setItem(KEY, JSON.stringify(list.slice(0, MAX_ITEMS)))
  window.dispatchEvent(new CustomEvent(RECENTLY_VIEWED_CHANGED))
}

/** 放到最前面；看過的先移掉，不會重複 */
export function addRecentlyViewed(item) {
  save([item, ...readRecentlyViewed().filter((x) => x.productId !== item.productId)])
}

/** 更新清單裡某個商品的部分欄位（例如收藏數）；不在清單裡就不做 */
export function updateRecentlyViewed(productId, changes) {
  const list = readRecentlyViewed()
  const item = list.find((x) => x.productId === productId)
  if (!item) return
  Object.assign(item, changes)
  save(list)
}

export function clearRecentlyViewed() {
  if (!localStorage.getItem(KEY)) return
  localStorage.removeItem(KEY)
  window.dispatchEvent(new CustomEvent(RECENTLY_VIEWED_CHANGED))
}
