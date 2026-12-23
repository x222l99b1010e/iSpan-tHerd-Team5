/** 品牌頁的網址，例如 /brands/natures-way-1001。只有結尾的編號有作用，前面是給人看的品牌名稱 */
export function toBrandSlug(name, id) {
  const slug = String(name ?? '')
    .trim()
    .toLowerCase()
    .replace(/&/g, 'and')
    .replace(/\s+/g, '-')
    .replace(/[^a-z0-9-]/g, '')
    .replace(/-+/g, '-')
    .replace(/^-|-$/g, '')
  return `/brands/${slug ? `${slug}-` : ''}${id}`
}

/** 品牌 A–Z 頁上每個字母區塊的 id，字母索引跳轉用 */
export const letterId = (letter) => `letter-${letter}`
