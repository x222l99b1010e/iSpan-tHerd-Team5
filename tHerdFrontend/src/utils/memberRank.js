import { MAIN_COLOR } from '@/constants/colors'

/** 等級的代表色，會員中心的等級標籤和等級優惠券用同一組；文字都是白色 */
export const RANK_COLORS = [
  [/青銅/, 'rgb(138, 90, 43)'],
  [/白銀/, 'rgb(102, 114, 127)'],
  [/黃金/, 'rgb(148, 108, 0)'],
  [/白金/, 'rgb(74, 101, 128)'],
  [/鑽石/, 'rgb(47, 95, 168)'],
]

export const rankColor = (name) => RANK_COLORS.find(([words]) => words.test(name))?.[1] ?? MAIN_COLOR
