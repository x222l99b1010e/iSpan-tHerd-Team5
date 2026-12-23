/** 文章沒有自己的封面圖時用的圖。卡片只看得到圖的一段，position 是要露出來的高度，讓人物的臉不會被切掉 */
const COVERS = [
  { file: 'cover00.jpg', position: '15%' },
  { file: 'cover01.jpg', position: '29%' },
  { file: 'cover02.jpg', position: '30%' },
  { file: 'cover03.jpg', position: '41%' },
  { file: 'cover04.jpg', position: '48%' },
  { file: 'cover05.jpg', position: '47%' },
  { file: 'cover06.jpg', position: '42%' },
  ...Array.from({ length: 14 }, (_, i) => ({ file: `cover${String(i + 7).padStart(2, '0')}.png`, position: '50%' })),
].map(({ file, position }) => ({ src: `/images/CntFolder/${file}`, position }))

/** 隨機挑幾張不重複的封面圖：[{ src, position }] */
export function randomCovers(count) {
  const rest = [...COVERS]
  return Array.from({ length: Math.min(count, rest.length) }, () => rest.splice(Math.floor(Math.random() * rest.length), 1)[0])
}
