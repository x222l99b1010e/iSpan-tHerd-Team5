import { onBeforeUnmount, ref } from 'vue'
import { Modal } from 'bootstrap'

/** 開關 Bootstrap 視窗。離開頁面時一起關掉，灰色背景才不會留在畫面上 */
export function useModal() {
  const element = ref(null)

  const show = () => Modal.getOrCreateInstance(element.value).show()
  const hide = () => Modal.getInstance(element.value)?.hide()

  onBeforeUnmount(() => {
    const target = element.value
    const modal = target && Modal.getInstance(target)
    if (!modal) return
    if (!target.classList.contains('show')) return modal.dispose()
    target.addEventListener('hidden.bs.modal', () => modal.dispose(), { once: true })
    modal.hide()
  })

  return { element, show, hide }
}
