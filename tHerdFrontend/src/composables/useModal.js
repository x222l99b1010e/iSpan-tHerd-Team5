import { onBeforeUnmount, onMounted, ref } from 'vue'
import { Modal, Offcanvas } from 'bootstrap'

const PHASES = ['show', 'shown', 'hide', 'hidden']

/**
 * 離開頁面時把還開著的視窗或側邊選單關好，灰色背景與鎖住的捲動才不會留在下一頁。
 * Bootstrap 開到一半不能關、關到一半不能清掉，要等它的動畫跑完
 */
function closeOnLeave(element, Component, kind) {
  let phase = 'hidden'

  onMounted(() => {
    for (const name of PHASES) element.value.addEventListener(`${name}.bs.${kind}`, () => (phase = name))
  })

  onBeforeUnmount(() => {
    const target = element.value
    const instance = target && Component.getInstance(target)
    if (!instance) return
    const dispose = () => {
      instance.dispose()
      // 開到一半時離開，Bootstrap 會把視窗放回頁面上
      target.remove()
    }
    if (phase === 'hidden') return dispose()
    target.addEventListener(`hidden.bs.${kind}`, dispose, { once: true })
    if (phase === 'show') target.addEventListener(`shown.bs.${kind}`, () => instance.hide(), { once: true })
    else if (phase === 'shown') instance.hide()
  })
}

/** 開關 Bootstrap 視窗 */
export function useModal() {
  const element = ref(null)
  closeOnLeave(element, Modal, 'modal')

  const show = () => Modal.getOrCreateInstance(element.value).show()
  const hide = () => Modal.getInstance(element.value)?.hide()
  return { element, show, hide }
}

/** 從側邊滑出的選單。打開由 data-bs-toggle 的按鈕負責 */
export function useOffcanvas() {
  const element = ref(null)
  closeOnLeave(element, Offcanvas, 'offcanvas')

  const hide = () => Offcanvas.getInstance(element.value)?.hide()
  return { element, hide }
}
