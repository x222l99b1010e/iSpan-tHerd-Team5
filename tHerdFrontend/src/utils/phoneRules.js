// 和後端 UserProfileRules.CheckPhone 同一套規則，改了要一起改
export function phoneError(value) {
  if (!value) return ''
  if (!/^[0-9+\-\s()#]{1,20}$/.test(value)) return '電話只能有數字、+、-、括號與空白，最多 20 字'
  return value.replace(/\D/g, '').length >= 8 ? '' : '電話至少要有 8 個數字'
}
