import { watchEffect } from 'vue'

const SITE = 'tHerd'

export function setPageTitle(title) {
  document.title = title ? `${title}｜${SITE}` : SITE
}

/**
 * 瀏覽器分頁上的標題要等資料讀完才知道的頁面用，例如商品名稱。讀到之前是路由的 meta.title
 * @param {() => string | undefined} getTitle
 */
export function usePageTitle(getTitle) {
  watchEffect(() => {
    const title = getTitle()
    if (title) setPageTitle(title)
  })
}
