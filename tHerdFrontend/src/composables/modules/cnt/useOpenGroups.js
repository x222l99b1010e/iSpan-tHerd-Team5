import { computed, ref } from 'vue'

/**
 * 營養素分類的展開與收合。搜尋時一律展開才看得到結果，這時不能收合
 * @param {() => string[]} names 畫面上的分類
 * @param {() => boolean} isSearching
 */
export function useOpenGroups(names, isSearching) {
  const opened = ref([])
  const isOpen = (name) => isSearching() || opened.value.includes(name)
  const allOpen = computed(() => names().every(isOpen))

  function toggle(name) {
    if (isSearching()) return
    opened.value = opened.value.includes(name) ? opened.value.filter((open) => open !== name) : [...opened.value, name]
  }
  const toggleAll = () => (opened.value = allOpen.value ? [] : names())

  return { opened, isOpen, allOpen, toggle, toggleAll }
}
