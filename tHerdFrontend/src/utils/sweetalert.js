import Swal from 'sweetalert2'
import { MAIN_COLOR } from '@/constants/colors'

const DANGER_COLOR = '#dc3545'

const dialog = (icon, defaultTitle) => (message, title = defaultTitle) =>
  Swal.fire({ icon, title, text: message, confirmButtonText: '確定', confirmButtonColor: MAIN_COLOR })

export const success = dialog('success', '成功！')
export const error = dialog('error', '錯誤！')
export const warning = dialog('warning', '注意！')
export const info = dialog('info', '提示')

/**
 * 請使用者確認，回傳有沒有按下確認
 * @param {{ confirmText?: string, cancelText?: string, danger?: boolean }} options danger 是刪除這類不能復原的動作，確認鈕用紅色
 */
export async function confirm(message, title = '確認操作', { confirmText = '確定', cancelText = '取消', danger = false } = {}) {
  const { isConfirmed } = await Swal.fire({
    icon: danger ? 'warning' : 'question',
    title,
    text: message,
    showCancelButton: true,
    confirmButtonText: confirmText,
    cancelButtonText: cancelText,
    confirmButtonColor: danger ? DANGER_COLOR : MAIN_COLOR,
    reverseButtons: true,
  })
  return isConfirmed
}

/** 畫面右下角的短訊息，過幾秒自己消失；滑鼠移上去時先停住 */
export const toast = (message, icon = 'success', timer = 3000) =>
  Swal.fire({
    toast: true,
    position: 'bottom-end',
    icon,
    titleText: message,
    showConfirmButton: false,
    timer,
    timerProgressBar: true,
    didOpen: (element) => {
      element.addEventListener('mouseenter', Swal.stopTimer)
      element.addEventListener('mouseleave', Swal.resumeTimer)
    },
  })

/** 失敗原因要留久一點讓人看完 */
export const errorToast = (message) => toast(message, 'error', 6000)
