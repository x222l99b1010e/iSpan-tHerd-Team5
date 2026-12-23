/** 讓瀏覽器下載一個檔案，檔名裡不能用的字元換成「-」 */
export function downloadUrl(url, fileName) {
  const link = document.createElement('a')
  link.href = url
  link.download = fileName.replace(/[\\/:*?"<>|]/g, '-')
  link.click()
}

// Excel 會把這些開頭當成公式執行
const FORMULA_START = /^[=+\-@\t\r]/

function csvCell(value) {
  const text = typeof value === 'string' && FORMULA_START.test(value) ? `'${value}` : String(value ?? '')
  return `"${text.replace(/"/g, '""')}"`
}

export function downloadBlob(blob, fileName) {
  const url = URL.createObjectURL(blob)
  downloadUrl(url, fileName)
  URL.revokeObjectURL(url)
}

/** @param {(string | number | null)[][]} rows 第一列是標題 */
export function downloadCsv(rows, fileName) {
  const csv = rows.map((row) => row.map(csvCell).join(',')).join('\r\n')
  // 開頭的 BOM 讓 Excel 用 UTF-8 打開，中文才不會變成亂碼
  downloadBlob(new Blob(['\uFEFF', csv], { type: 'text/csv;charset=utf-8' }), fileName)
}
