// 商品搜尋的篩選條件與網址互轉，重新整理、上一頁與分享連結都會回到同一個結果

const asList = (value) => (value == null ? [] : [value].flat())
const toNumber = (value) => (value === undefined || value === '' || Number.isNaN(Number(value)) ? null : Number(value))
const toIds = (value) => String(value ?? '').split(',').map(Number).filter(Number.isInteger).filter((id) => id > 0)

export const emptyFilters = () => ({ brandIds: [], minPrice: null, maxPrice: null, rating: [], attributes: [] })

/** attributes 是 [{ attributeId, valueNames }]，網址上是一個選項一個 attr=編號:名稱 */
export function readFilters(query) {
  const attributes = new Map()
  for (const text of asList(query.attr)) {
    const [, id, name] = /^(\d+):(.+)$/.exec(text) ?? []
    if (id) attributes.set(Number(id), [...(attributes.get(Number(id)) ?? []), name])
  }
  return {
    brandIds: toIds(query.brands),
    minPrice: toNumber(query.min),
    maxPrice: toNumber(query.max),
    rating: toIds(query.stars),
    attributes: [...attributes].map(([attributeId, valueNames]) => ({ attributeId, valueNames })),
  }
}

export function toQuery({ brandIds, minPrice, maxPrice, rating, attributes }) {
  return {
    brands: brandIds.join(',') || undefined,
    min: minPrice ?? undefined,
    max: maxPrice ?? undefined,
    stars: rating.join(',') || undefined,
    attr: attributes.flatMap(({ attributeId, valueNames }) => valueNames.map((name) => `${attributeId}:${name}`)),
  }
}

export const countFilters = ({ brandIds, minPrice, maxPrice, rating, attributes }) =>
  brandIds.length +
  rating.length +
  (minPrice === null && maxPrice === null ? 0 : 1) +
  attributes.reduce((sum, { valueNames }) => sum + valueNames.length, 0)
