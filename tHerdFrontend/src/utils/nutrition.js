const GRAMS = { g: 1, mg: 1e-3, µg: 1e-6 }

/** 換算成公克，才能放在同一張圖上比大小；熱量、國際單位這類不是重量的回傳 null */
export const toGrams = (value, unit) => (unit in GRAMS ? value * GRAMS[unit] : null)

/** 大的數字不用小數，小的留三位有效數字 */
export function formatNumber(value) {
  const size = Math.abs(value)
  if (size >= 1) return value.toLocaleString('zh-TW', { maximumFractionDigits: size >= 100 ? 0 : size >= 10 ? 1 : 2 })
  return value.toLocaleString('zh-TW', { maximumSignificantDigits: 3 })
}

/** 含量加上單位。沒有檢驗資料和 0 是兩回事，所以寫「無資料」；沒有單位的是比值 */
export const formatAmount = (value, unit) => (value === null ? '無資料' : [formatNumber(value), unit].filter(Boolean).join(' '))

/** 依一個欄位分組，順序照第一次出現的先後 */
export function groupBy(list, getKey) {
  const groups = new Map()
  for (const item of list) {
    const key = getKey(item)
    if (!groups.has(key)) groups.set(key, [])
    groups.get(key).push(item)
  }
  return groups
}
