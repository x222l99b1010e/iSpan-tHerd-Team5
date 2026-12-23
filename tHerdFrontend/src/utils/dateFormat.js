const pad = (number) => String(number).padStart(2, '0')

/** 2026/01/05 */
export function formatDate(value) {
  if (!value) return ''
  const date = new Date(value)
  return `${date.getFullYear()}/${pad(date.getMonth() + 1)}/${pad(date.getDate())}`
}

/** 2026/01/05 14:30 */
export function formatDateTime(value) {
  if (!value) return ''
  const date = new Date(value)
  return `${formatDate(value)} ${pad(date.getHours())}:${pad(date.getMinutes())}`
}
