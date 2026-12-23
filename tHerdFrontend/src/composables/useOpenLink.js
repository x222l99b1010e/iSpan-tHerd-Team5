import { useRouter } from 'vue-router'
import { parseLink } from '@/utils/safeLink'

/** 打開後台設定的連結：站內直接換頁，其他網站開新分頁 */
export function useOpenLink() {
  const router = useRouter()
  return function openLink(link) {
    const target = parseLink(link)
    if (!target) return
    if (target.path) router.push(target.path)
    else window.open(target.href, '_blank', 'noopener,noreferrer')
  }
}
