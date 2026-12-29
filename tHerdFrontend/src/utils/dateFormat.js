const pad = (number) => String(number).padStart(2, '0')

/** 只有日期的字串，瀏覽器會當成格林威治時間，在美洲會變成前一天；補上時間就照當地算 */
const toDate = (value) => new Date(/^\d{4}-\d{2}-\d{2}$/.test(value) ? `${value}T00:00` : value)

/** 2026/01/05 */
export function formatDate(value) {
  if (!value) return ''
  const date = toDate(value)
  return `${date.getFullYear()}/${pad(date.getMonth() + 1)}/${pad(date.getDate())}`
}

/** 2026/01/05 14:30 */
export function formatDateTime(value) {
  if (!value) return ''
  const date = toDate(value)
  return `${formatDate(value)} ${pad(date.getHours())}:${pad(date.getMinutes())}`
}
