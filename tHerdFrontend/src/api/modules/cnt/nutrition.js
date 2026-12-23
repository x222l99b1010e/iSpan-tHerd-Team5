import { http } from '@/api/http'

export const getFoodCategories = async () => (await http.get('/cnt/nutrition/categories')).data.data

/** 全部營養素：[{ analyteId, name, category, unit, isCommon }] */
export const getAnalytes = async () => (await http.get('/cnt/nutrition/analytes')).data.data

/** 查食材，回傳分頁結果 */
export const searchFoods = async (params) => (await http.get('/cnt/nutrition/foods', { params })).data.data

export const getFood = async (id) => (await http.get(`/cnt/nutrition/foods/${id}`)).data.data

export const compareFoods = async (sampleIds, analyteIds) =>
  (await http.get('/cnt/nutrition/compare', { params: { sampleIds, analyteIds }, paramsSerializer: { indexes: null } })).data.data
