/** formatPrice(1280) 是「NT$ 1,280」 */
export function formatPrice(price, currency = 'NT$') {
  if (price === null || price === undefined) return ''
  return `${currency} ${price.toLocaleString()}`
}

/** 比原價便宜幾 %，沒有便宜時是 0 */
export function discountPercent(price, listPrice) {
  return listPrice > price && price > 0 ? Math.round((1 - price / listPrice) * 100) : 0
}

const NO_IMAGE = '/images/no-image.svg'

export const productImage = (url) => url || NO_IMAGE

/** 放在 img 的 @error：圖片壞掉時換成預設圖 */
export function useDefaultImage({ target }) {
  if (!target.src.endsWith(NO_IMAGE)) target.src = NO_IMAGE
}

/** 折扣的說法：0.8 是「8 折」，0.85 是「85 折」，0.05 是「0.5 折」 */
export function foldText(rate) {
  const percent = Math.round(rate * 100)
  return `${percent < 10 || percent % 10 === 0 ? percent / 10 : percent} 折`
}
