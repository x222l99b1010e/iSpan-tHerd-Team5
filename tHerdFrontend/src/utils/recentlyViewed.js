// 最近看過的商品，只存在這個瀏覽器
const KEY = 'recently_viewed_products'
const MAX_ITEMS = 10

/** 清單有變時在 window 上觸發，商品頁的「最近瀏覽」會重讀 */
export const RECENTLY_VIEWED_CHANGED = 'recently-viewed-updated'

export function readRecentlyViewed() {
  try {
    const list = JSON.parse(localStorage.getItem(KEY))
    return Array.isArray(list) ? list.filter((item) => item?.productId) : []
  } catch {
    return []
  }
}

/** 放到最前面；看過的先移掉，不會重複 */
export function addRecentlyViewed(item) {
  const list = [item, ...readRecentlyViewed().filter((x) => x.productId !== item.productId)]
  try {
    localStorage.setItem(KEY, JSON.stringify(list.slice(0, MAX_ITEMS)))
  } catch {
    // 瀏覽器空間滿了就不記這一筆，不影響看商品
    return
  }
  window.dispatchEvent(new CustomEvent(RECENTLY_VIEWED_CHANGED))
}

export function clearRecentlyViewed() {
  if (!localStorage.getItem(KEY)) return
  localStorage.removeItem(KEY)
  window.dispatchEvent(new CustomEvent(RECENTLY_VIEWED_CHANGED))
}
