// 和後端 Identity 的密碼規則一致，畫面先提醒，最後由後端檢查
export const PASSWORD_RULES = [
  { text: '至少 8 碼', test: (value) => value.length >= 8 },
  { text: '包含大寫英文', test: (value) => /[A-Z]/.test(value) },
  { text: '包含小寫英文', test: (value) => /[a-z]/.test(value) },
  { text: '包含數字', test: (value) => /[0-9]/.test(value) },
  { text: '包含符號（例如 !@#$%）', test: (value) => /[^A-Za-z0-9]/.test(value) },
]

/** 第一條不符合的規則；都符合回空字串 */
export function passwordError(value) {
  const broken = PASSWORD_RULES.find((rule) => !rule.test(value ?? ''))
  return broken ? `密碼需${broken.text}` : ''
}
