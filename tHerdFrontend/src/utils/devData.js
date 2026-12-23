// 本機開發用的測試帳號與註冊資料，寫在不進版控的 .env.development.local（格式見 .env.example）。
// 正式版這兩個都是空的
function parse(name, text) {
  if (!text) return null
  try {
    return JSON.parse(text)
  } catch {
    console.error(`${name} 不是正確的 JSON，請對照 .env.example`)
    return null
  }
}

export const devAccounts = (import.meta.env.DEV && parse('VITE_DEV_ACCOUNTS', import.meta.env.VITE_DEV_ACCOUNTS)) || []
export const devRegistration = import.meta.env.DEV ? parse('VITE_DEV_REGISTRATION', import.meta.env.VITE_DEV_REGISTRATION) : null
