<template>
  <AccountLayout title="我的最愛">
        <div class="header">
          <h2 class="title">已收藏的商品</h2>
          <div class="tools">
            <el-input
              v-model="q"
              placeholder="輸入商品名稱搜尋…"
              clearable
              class="w-64"
              @clear="handleSearch"
              @keyup.enter="handleSearch"
            >
              <template #append>
                <el-button :loading="loading" @click="handleSearch">
                  <i class="bi bi-search"></i>
                </el-button>
              </template>
            </el-input>

            <el-button class="ms-2" @click="clearFilters">清除篩選</el-button>

            <el-select v-model="pageSize" class="ms-2 w-28" @change="handlePageSize">
              <el-option v-for="s in pageSizeOptions" :key="s" :label="s + ' /頁'" :value="s" />
            </el-select>

            <el-button class="ms-2" :loading="loading" @click="refresh">
              <i class="bi bi-arrow-clockwise me-1"></i> 重新整理
            </el-button>
          </div>
        </div>

        <el-card shadow="never" class="card">
          <!-- 載入狀態 -->
          <div v-if="loading" class="mt-2">
            <el-skeleton animated :rows="5" />
          </div>

          <!-- 錯誤 -->
          <el-alert
            v-else-if="errorMsg"
            :title="errorMsg"
            type="error"
            show-icon
            :closable="false"
          />

          <!-- 空清單 -->
          <div v-else-if="filteredItems.length === 0" class="empty-list">
            <i class="bi bi-emoji-neutral"></i>
            <div class="hint">沒有符合條件的收藏商品</div>
          </div>

          <!-- 表格 -->
          <el-table
            v-else
            :data="pagedItems"
            stripe
            highlight-current-row
            class="fav-table"
          >
            <el-table-column label="" width="10">
              <template #default="{ row }">
                <span class="dot" :class="{ off: !row.isPublished }"></span>
              </template>
            </el-table-column>

            <el-table-column prop="productName" label="商品名稱" min-width="240">
              <template #default="{ row }">
                <a class="link" @click.prevent="goProduct(row.productId)">{{ row.productName }}</a>
                <el-tag v-if="row.badge" class="ms-2" type="success" size="small" effect="light">{{ row.badge }}</el-tag>
              </template>
            </el-table-column>

            <el-table-column prop="isPublished" label="上架" width="90" align="center">
              <template #default="{ row }">
                <el-tag size="small" :type="row.isPublished ? 'success' : 'info'">
                  {{ row.isPublished ? '已上架' : '未上架' }}
                </el-tag>
              </template>
            </el-table-column>

            <el-table-column prop="createdDate" label="收藏日期" width="160" align="center">
              <template #default="{ row }">
                {{ formatDate(row.createdDate) }}
              </template>
            </el-table-column>

            <el-table-column label="動作" width="160" align="center">
              <template #default="{ row }">
                <el-button size="small" type="primary" plain @click="goProduct(row.productId)">
                  前往商品
                </el-button>
                <el-button size="small" type="danger" plain :loading="removingId === row.productId" @click="removeOne(row.productId)">
                  移除
                </el-button>
              </template>
            </el-table-column>
          </el-table>

          <!-- 分頁 -->
          <div v-if="filteredItems.length > 0" class="pager">
            <el-pagination
              background
              layout="prev, pager, next"
              :current-page="page"
              :page-size="pageSize"
              :total="filteredTotal"
              @current-change="handlePage"
            />
          </div>
        </el-card>
  </AccountLayout>
</template>

<script setup>
import { ref, computed, onMounted, onBeforeUnmount, nextTick } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import { http } from '@/api/http'
import { useAuthStore } from '@/stores/auth'
import AccountLayout from '@/components/account/AccountLayout.vue'

const router = useRouter()
const auth = useAuthStore()

const isLoggedIn = computed(() => !!auth?.user)

// UI 狀態
const loading = ref(false)
const removingId = ref(0)
const errorMsg = ref('')

// 分頁/查詢
const items = ref([])      // 伺服器回來的當頁資料
const total = ref(0)       // 伺服器記錄的總數（未過濾）
const page = ref(1)
const pageSize = ref(10)
const pageSizeOptions = [10, 20, 50]
const q = ref('')          // 查詢字串（目前前端過濾；若未來 API 提供 ?q= 可直接串上去）

// 輔助
function formatDate(v) {
  try {
    const d = new Date(v)
    const y = d.getFullYear()
    const m = String(d.getMonth() + 1).padStart(2, '0')
    const day = String(d.getDate()).padStart(2, '0')
    return `${y}/${m}/${day}`
  } catch {
    return ''
  }
}

// 讀列表（從後端）
async function fetchFavorites() {
  loading.value = true
  errorMsg.value = ''
  try {
    // const { data } = await http.get(`/user/favorites?page=${page.value}&pageSize=${pageSize.value}`)
    const { data } = await http.get(`/user/favorites`, {
   params: { page: page.value, pageSize: pageSize.value, q: (q.value || '').trim() || undefined }})
    // 後端回 { items, total, page, pageSize }
    items.value = Array.isArray(data?.items) ? data.items : []
    total.value = Number(data?.total ?? 0)
  } catch (err) {
    if (err?.response?.status === 401) {
      errorMsg.value = '請先登入'
    } else {
      errorMsg.value = err?.response?.data?.error || '載入失敗，請稍後再試'
    }
    items.value = []
    total.value = 0
  } finally {
    loading.value = false
  }
}

// 重新整理
async function refresh() {
  await fetchFavorites()
}

// 搜尋（前端過濾）
function handleSearch() {
  // 搜尋時回到第一頁（在前端分頁中處理）
  page.value = 1
}

// 清除篩選：清掉關鍵字，回第 1 頁重新讀取
function clearFilters() {
  q.value = ''
  page.value = 1
  fetchFavorites()
}

// 調整每頁筆數
function handlePageSize() {
  page.value = 1
  fetchFavorites()
}

// 換頁
function handlePage(p) {
  page.value = p
  // 注意：因為我們還有前端過濾，如果希望過濾在伺服器端，建議後端支援 ?q=
  // 目前維持後端分頁 + 前端搜尋的混合：仍抓該頁，再在前端過濾顯示
  fetchFavorites()
}

// 前往商品詳情
function goProduct(productId) {
  if (router.hasRoute('product-detail')) {
    router.push({ name: 'product-detail', params: { id: productId } })
  } else {
    ElMessage.info('尚未設定商品詳情路由')
  }
}

// 移除一筆最愛
async function removeOne(productId) {
  try {
    await ElMessageBox.confirm('確定要從願望清單中移除此商品嗎？', '移除最愛', {
      confirmButtonText: '移除',
      cancelButtonText: '取消',
      type: 'warning',
      autofocus: false,
      confirmButtonClass: 'el-button--danger',
    })
  } catch {
    return
  }

  removingId.value = productId
  try {
    await http.delete(`/user/favorites/${productId}`)
    // 從當前資料移除，或重新載入
    const idx = items.value.findIndex(x => x.productId === productId)
    if (idx >= 0) items.value.splice(idx, 1)

    ElMessage.success('已移除')
    // 通知側欄刷新徽章
    window.dispatchEvent(new CustomEvent('favorite-changed'))

    // 若刪到當頁無資料且頁碼 > 1，自動往前一頁
    await nextTick()
    if (items.value.length === 0 && page.value > 1) {
      page.value = page.value - 1
      await fetchFavorites()
    }
  } catch (err) {
    const msg = err?.response?.data?.error || '移除失敗'
    ElMessage.error(msg)
  } finally {
    removingId.value = 0
  }
}

/** 前端過濾結果（目前只對 productName 做包含式搜尋） */
const filteredItems = computed(() => {
  const s = (q.value || '').trim().toLowerCase()
  if (!s) return items.value
  return items.value.filter(x => (x.productName || '').toLowerCase().includes(s))
})

/**
 * 因為我們同時有「後端分頁」和「前端搜尋」，為避免複雜度，
 * 這裡讓搜尋僅影響「當頁」上的資料（filteredItems），分頁仍用後端。
 * 若你要改成「完全由後端搜尋 + 分頁」，建議讓 API 支援 ?q= 並在 fetchFavorites() 帶上。
 */
const filteredTotal = computed(() => filteredItems.value.length)
const pagedItems = computed(() => filteredItems.value) // 目前 filtered 就是當頁資料

// 首次載入 & 監聽全域事件（商品頁加/移最愛後）
function onFavChanged() {
  fetchFavorites()
}

onMounted(() => {
  if (isLoggedIn.value) {
    fetchFavorites()
  }
  window.addEventListener('favorite-changed', onFavChanged)
})

onBeforeUnmount(() => {
  window.removeEventListener('favorite-changed', onFavChanged)
})
</script>

<style scoped>
.title {
  margin: 0 0 12px 0;
  font-size: 22px;
  font-weight: 700;
  color: #2c3e50;
}
.header {
  display:flex; align-items:center; justify-content:space-between;
  margin-bottom: 12px; flex-wrap: wrap; gap: 8px;
}
.tools { display:flex; flex-wrap:wrap; align-items:center; gap:8px; }
.w-64 { width: min(16rem, 100%); }
.w-28 { width: 7rem; }

/* ===== 卡片：沿用青綠邊線樣式（和 UserMe 同色） ===== */
.card {
  border: 1px solid rgb(77, 180, 193);
  border-radius: 6px;
  background: #fff;
}

/* ===== 表格內元素顏色／連結樣式 ===== */
.fav-table .dot {
  display:inline-block; width:8px; height:8px; border-radius:999px; background:#f56c6c;
}
.fav-table .dot.off { background:#c0c4cc; }

.link { cursor:pointer; color:#4183c4; }
.link:hover { text-decoration: underline; }

.empty-list {
  padding: 28px 0;
  color: #4a5568;
  display:flex; align-items:center; gap:8px; justify-content:center;
}

/* 分頁區塊 */
.pager { display:flex; justify-content:center; margin-top:14px; }
</style>
