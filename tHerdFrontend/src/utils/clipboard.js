import { toast } from '@/utils/sweetalert'

/** 複製文字並說明有沒有成功。瀏覽器不允許時由使用者自己選取 */
export async function copyText(text, { done = '已經複製', failed = '瀏覽器不允許複製，請手動選取' } = {}) {
  try {
    await navigator.clipboard.writeText(text)
    toast(done)
  } catch {
    toast(failed, 'warning')
  }
}
