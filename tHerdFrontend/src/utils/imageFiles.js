const EXTENSIONS = ['jpg', 'jpeg', 'png', 'gif', 'webp', 'bmp', 'avif']

/** 選檔視窗只列出後端收的圖片格式（AssetUploadRules） */
export const IMAGE_ACCEPT = EXTENSIONS.map((extension) => `.${extension}`).join(',')
export const IMAGE_FORMATS = 'JPG、PNG、GIF、WebP、BMP 或 AVIF'

/** 不能上傳的原因；可以上傳時是空字串 */
export function imageError(file, maxMegaBytes) {
  if (!EXTENSIONS.includes(file.name.split('.').pop().toLowerCase())) return `請用 ${IMAGE_FORMATS} 圖片`
  return file.size > maxMegaBytes * 1024 * 1024 ? `圖片最多 ${maxMegaBytes} MB` : ''
}
