<!-- 評價：星等分布、常提到的內容、撰寫評價與清單 -->
<template>
  <h2 class="h4 mb-4">顧客評價</h2>

  <div class="row mb-4">
    <div class="col-lg-4 mb-4">
      <div class="p-4 border rounded bg-light text-center">
        <div class="display-3 fw-bold">{{ product.avgRating }}</div>
        <StarRating :rating="product.avgRating" class="fs-4" />
        <div class="text-muted mb-3">{{ product.reviewCount.toLocaleString() }} 則評價的平均</div>

        <div v-for="stars in [5, 4, 3, 2, 1]" :key="stars" class="d-flex align-items-center gap-2 mb-2 small">
          <span class="text-nowrap">{{ stars }} 星</span>
          <div class="progress flex-grow-1" role="presentation">
            <div class="progress-bar bg-success" :style="{ width: `${(countOf(stars) / Math.max(ratedCount, 1)) * 100}%` }"></div>
          </div>
          <span class="count text-muted">{{ countOf(stars).toLocaleString() }}</span>
        </div>

        <button type="button" class="btn btn-primary w-100 mt-3" :disabled="checking" @click="openForm">
          <i class="bi bi-pencil-square me-2"></i>撰寫評價
        </button>
        <div class="text-muted small mt-2">買過這個商品、訂單完成的會員可以寫</div>
      </div>
    </div>

    <div v-if="product.reviews.length" class="col-lg-8">
      <template v-if="topics.length">
        <h3 class="h6 fw-bold"><i class="bi bi-chat-quote text-warning me-2"></i>評價常提到的內容</h3>
        <p class="text-muted small mb-2">數字是{{ isPartial ? `最新 ${product.reviews.length} 則評價裡` : '' }}提到這些字的則數，不分好評或負評。點選可以只看這些評價。</p>
        <div class="mb-3">
          <button
            v-for="topic in topics"
            :key="topic.name"
            type="button"
            class="btn btn-sm me-2 mb-2"
            :class="selectedTopics.includes(topic.name) ? 'btn-success' : 'btn-outline-success'"
            :aria-pressed="selectedTopics.includes(topic.name)"
            @click="toggleTopic(topic.name)"
          >
            {{ topic.name }} {{ topic.count }}
          </button>
          <button v-if="selectedTopics.length" type="button" class="btn btn-sm btn-outline-secondary mb-2" @click="selectedTopics = []">清除篩選</button>
        </div>
      </template>
      <select v-model="sortBy" class="form-select form-select-sm sort-select" aria-label="評價排序">
        <option value="newest">最新評價</option>
        <option value="high">評分：高到低</option>
        <option value="low">評分：低到高</option>
      </select>
    </div>
  </div>

  <form v-if="form" class="mb-4 p-4 border rounded bg-light" @submit.prevent="submit">
    <h3 class="h5 mb-3">撰寫您的評價</h3>
    <fieldset class="mb-3">
      <legend class="form-label fs-6 fw-bold">評分 *</legend>
      <div class="d-flex gap-2" @mouseleave="hovered = 0">
        <label v-for="i in 5" :key="i" class="star-option" @mouseenter="hovered = i">
          <input v-model="form.rating" type="radio" name="rating" :value="i" class="visually-hidden" :aria-label="`${i} 顆星`" />
          <i class="bi fs-3" :class="i <= (hovered || form.rating) ? 'bi-star-fill text-warning' : 'bi-star text-muted'"></i>
        </label>
      </div>
    </fieldset>
    <div class="mb-3">
      <label for="review-title" class="form-label fw-bold">標題 *</label>
      <input id="review-title" v-model="form.title" class="form-control" placeholder="簡短描述您的體驗" :maxlength="MAX_TITLE" />
      <small class="text-muted">{{ form.title.length }}/{{ MAX_TITLE }}</small>
    </div>
    <div class="mb-3">
      <label for="review-content" class="form-label fw-bold">評價內容 *</label>
      <textarea id="review-content" v-model="form.content" class="form-control" rows="5" placeholder="分享您的使用體驗..." :maxlength="MAX_CONTENT"></textarea>
      <small class="text-muted">{{ form.content.length }}/{{ MAX_CONTENT }}</small>
    </div>
    <div class="d-flex justify-content-end gap-2">
      <button type="button" class="btn btn-secondary" @click="form = null">取消</button>
      <button class="btn btn-primary" :disabled="!isComplete || submitting">
        <span v-if="submitting" class="spinner-border spinner-border-sm me-2"></span>送出評價
      </button>
    </div>
  </form>

  <template v-if="shown.length">
    <article v-for="review in shown.slice(0, visible)" :key="review.reviewId" class="mb-4 p-4 border rounded">
      <div class="d-flex align-items-center mb-3">
        <i class="bi bi-person-circle fs-2 text-secondary me-3"></i>
        <div>
          <div class="fw-bold">{{ review.userName }}</div>
          <div class="text-muted small">{{ formatDate(review.createdDate) }}</div>
        </div>
      </div>
      <StarRating :rating="review.rating" class="mb-2" />
      <h3 class="h6 fw-bold mb-2">{{ review.title }}</h3>
      <p class="review-content mb-0">{{ review.content }}</p>
      <div v-if="review.images.length" class="mt-3">
        <a v-for="url in review.images" :key="url" :href="url" target="_blank" rel="noopener" class="me-2">
          <img :src="url" alt="評價圖片" class="review-image" loading="lazy" @error="useDefaultImage" />
        </a>
      </div>
    </article>
    <div v-if="shown.length > visible" class="text-center">
      <button type="button" class="btn btn-outline-primary" @click="visible += PAGE_SIZE">載入更多評價</button>
    </div>
    <p v-else-if="isPartial" class="text-center text-muted small">只列出最新的 {{ product.reviews.length }} 則評價</p>
  </template>
  <div v-else class="text-center text-muted py-5">
    <i class="bi bi-chat-left-text fs-1"></i>
    <p class="mt-3">還沒有評價</p>
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { errorText } from '@/api/http'
import { submitReview, whyCannotReview } from '@/api/modules/prod/products'
import StarRating from '@/components/modules/prod/common/StarRating.vue'
import { useSignInLinks } from '@/composables/useSignInLinks'
import { useAuthStore } from '@/stores/auth'
import { formatDate } from '@/utils/dateFormat'
import { useDefaultImage } from '@/utils/productUtils'
import { info, error as showError, success } from '@/utils/sweetalert'

const PAGE_SIZE = 10
// 與後端 ProductReviewService 相同
const MAX_TITLE = 100
const MAX_CONTENT = 2000

/** 只算有沒有提到，不判斷好壞；不放療效相關的字 */
const TOPIC_WORDS = {
  價格: ['價格', '便宜', '划算', '超值', 'cp值', '實惠', '優惠'],
  '味道與口感': ['味道', '好吃', '難吃', '口味', '口感', '腥味', '香味'],
  包裝: ['包裝', '瓶子', '瓶裝', '盒子'],
  顆粒與吞服: ['吞', '顆粒', '膠囊', '藥丸'],
  品質與成分: ['品質', '質量', '純度', '成分'],
  回購: ['回購', '再買', '再次購買', '繼續購買'],
}

const props = defineProps({ product: { type: Object, required: true } })
const emit = defineEmits(['reviewed'])

const { signIn } = useSignInLinks()
const router = useRouter()
const auth = useAuthStore()

const countOf = (stars) => props.product.ratingCounts[stars - 1]
const ratedCount = computed(() => props.product.ratingCounts.reduce((sum, count) => sum + count, 0))
const isPartial = computed(() => ratedCount.value > props.product.reviews.length)

const mentions = (review, name) => {
  const text = `${review.title ?? ''} ${review.content ?? ''}`.toLowerCase()
  return TOPIC_WORDS[name].some((word) => text.includes(word))
}
const topics = computed(() =>
  Object.keys(TOPIC_WORDS)
    .map((name) => ({ name, count: props.product.reviews.filter((review) => mentions(review, name)).length }))
    .filter((topic) => topic.count > 0)
    .sort((a, b) => b.count - a.count),
)

const selectedTopics = ref([])
const sortBy = ref('newest')
const visible = ref(PAGE_SIZE)
const toggleTopic = (name) =>
  (selectedTopics.value = selectedTopics.value.includes(name) ? selectedTopics.value.filter((x) => x !== name) : [...selectedTopics.value, name])
watch([selectedTopics, sortBy], () => (visible.value = PAGE_SIZE))

/** 後端已經由新到舊排好 */
const shown = computed(() => {
  const chosen = selectedTopics.value
  const list = props.product.reviews.filter((review) => !chosen.length || chosen.some((name) => mentions(review, name)))
  if (sortBy.value === 'high') return list.sort((a, b) => b.rating - a.rating)
  if (sortBy.value === 'low') return list.sort((a, b) => a.rating - b.rating)
  return list
})

const form = ref(null)
const hovered = ref(0)
const checking = ref(false)
const submitting = ref(false)
const isComplete = computed(() => form.value.rating > 0 && form.value.title.trim() && form.value.content.trim())

async function openForm() {
  if (!auth.isAuthenticated) return router.push(signIn.value)
  if (form.value) return
  checking.value = true
  try {
    const reason = await whyCannotReview(props.product.productId)
    if (reason) info(reason, '現在不能寫評價')
    else form.value = { rating: 0, title: '', content: '' }
  } catch (err) {
    showError(errorText(err))
  } finally {
    checking.value = false
  }
}

async function submit() {
  submitting.value = true
  try {
    await submitReview(props.product.productId, form.value)
    form.value = null
    selectedTopics.value = []
    sortBy.value = 'newest'
    emit('reviewed')
    success('感謝您的分享', '評價已送出')
  } catch (err) {
    showError(errorText(err, '評價送出失敗，請稍後再試'))
  } finally {
    submitting.value = false
  }
}
</script>

<style scoped>
.progress {
  height: 8px;
}
.count {
  min-width: 2.5rem;
  text-align: right;
}
.sort-select {
  max-width: 200px;
}
.star-option {
  cursor: pointer;
}
.star-option:focus-within {
  outline: 2px solid var(--main-color);
  border-radius: var(--radius-sm);
}
.review-content {
  line-height: 1.6;
  color: var(--bs-secondary-color);
  white-space: pre-line;
}
.review-image {
  width: 100px;
  height: 100px;
  object-fit: cover;
  border-radius: var(--radius);
}
</style>
