<!-- 會員等級：目前等級、離升級與保級還差多少、各等級的門檻與優惠 -->
<template>
  <section class="rank-card">
    <h2 class="rank-title">會員等級</h2>
    <p v-if="failed" class="text-muted mb-0">
      會員等級沒有讀到
      <button type="button" class="btn btn-link p-0 align-baseline" @click="load">再試一次</button>
    </p>
    <template v-else-if="rank">
      <div class="d-flex flex-wrap align-items-center gap-2 mb-3">
        <span class="rank-badge" :style="{ backgroundColor: rankColor(current.name) }">{{ current.name }}</span>
        <span v-if="rank.expireDate">有效到 {{ expireText }}</span>
        <router-link v-if="offersOf(current).length" class="btn btn-sm btn-outline-primary ms-md-auto" :to="{ name: 'mkt-coupons' }">領取等級優惠券</router-link>
      </div>

      <p class="mb-1">
        {{ rank.year }} 年已消費 <strong>{{ formatPrice(rank.spent) }}</strong>，<template v-if="next">再消費 <strong>{{ formatPrice(next.upgradeAmount - rank.spent) }}</strong> 就升級為{{ next.name }}</template>
        <template v-else>已經是最高等級</template>
      </p>
      <ProgressBar v-if="next" class="mb-2" :value="rank.spent" :max="next.upgradeAmount" aria-label="離下一個等級的進度" />
      <p v-if="keepText" class="mb-2">{{ keepText }}</p>

      <table class="table align-middle mt-3 mb-2">
        <thead>
          <tr><th>等級</th><th>一年內滿多少升級</th><th>滿多少保級</th><th>等級優惠</th></tr>
        </thead>
        <tbody>
          <tr v-for="level in rank.levels" :key="level.rankId" :class="{ 'is-current': level === current }" :aria-current="level === current || undefined">
            <td class="level-name">{{ level.name }}<span v-if="level === current" class="ms-1 small">（目前）</span></td>
            <td data-label="升級">{{ level.upgradeAmount > 0 ? formatPrice(level.upgradeAmount) : '—' }}</td>
            <td data-label="保級">{{ level.renewalAmount > 0 ? formatPrice(level.renewalAmount) : '—' }}</td>
            <td class="level-offers">
              <span v-if="!offersOf(level).length" class="text-muted">沒有等級優惠</span>
              <div v-for="offer in offersOf(level)" :key="offer.couponId">{{ offerText(offer) }}</div>
            </td>
          </tr>
        </tbody>
      </table>
      <ul class="rules text-muted small mb-0">
        <li>消費金額是當年已完成訂單的商品金額，扣掉折扣與退款，不含運費。</li>
        <li>達到升級金額馬上升級，有效到隔年年底。</li>
        <li>到期那一年滿保級金額就再延一年；沒有滿，隔年 1 月 1 日降一級。</li>
      </ul>
    </template>
  </section>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue'
import { http } from '@/api/http'
import ProgressBar from '@/components/modules/ord/ProgressBar.vue'
import { couponDiscount } from '@/utils/coupon'
import { rankColor } from '@/utils/memberRank'
import { formatPrice } from '@/utils/productUtils'

const rank = ref(null)
const failed = ref(false)

const currentIndex = computed(() => rank.value.levels.findIndex((level) => level.rankId === rank.value.rankId))
const current = computed(() => rank.value.levels[currentIndex.value])
const next = computed(() => rank.value.levels[currentIndex.value + 1])
const expireText = computed(() => rank.value.expireDate.replaceAll('-', '/'))

/** 保級只看有效期的最後一年 */
const keepText = computed(() => {
  const { expireDate, year, spent } = rank.value
  if (!expireDate) return ''
  const lastYear = Number(expireDate.slice(0, 4))
  const amount = current.value.renewalAmount
  if (lastYear > year) return `${lastYear} 年消費滿 ${formatPrice(amount)}，${current.value.name}再延一年。`
  return spent >= amount
    ? `今年已經達到保級金額，${current.value.name}會延到 ${year + 1}/12/31。`
    : `今年再消費 ${formatPrice(amount - spent)} 就能保級，${current.value.name}延到 ${year + 1}/12/31。`
})

const offersOf = (level) => rank.value.offers.filter((offer) => offer.rankIds.includes(level.rankId))

const offerText = (offer) =>
  `${offer.couponName}：${offer.discountAmount > 0 ? '折 ' : ''}${couponDiscount(offer)}${offer.threshold > 0 ? `（滿 ${formatPrice(offer.threshold)}）` : ''}`

async function load() {
  failed.value = false
  try {
    const { data } = await http.get('/user/rank')
    rank.value = data.data
  } catch (err) {
    console.error('會員等級讀取失敗', err)
    failed.value = true
  }
}
onMounted(load)
</script>

<style scoped>
.rank-card {
  margin-top: 16px;
  padding: 16px;
  border: 1px solid rgb(77, 180, 193);
  border-radius: 6px;
  background: #fff;
}
.rank-title {
  margin-bottom: 10px;
  font-size: 1rem;
  font-weight: 700;
  color: #2c3e50;
}
.rank-badge {
  padding: 4px 14px;
  border-radius: 999px;
  color: #fff;
  font-weight: 600;
}
.is-current > td {
  background: rgba(77, 180, 193, 0.15);
  font-weight: 600;
}
.rules {
  padding-left: 1.2em;
}

/* 手機放不下四欄，一級排成一塊：名稱、升級與保級金額、優惠 */
@media (max-width: 768px) {
  thead {
    display: none;
  }
  tbody tr {
    display: grid;
    grid-template-columns: 1fr 1fr;
    border-bottom: 1px solid var(--bs-border-color);
  }
  tbody td {
    padding: 4px 8px;
    border: 0;
  }
  tbody td[data-label]::before {
    content: attr(data-label) '　';
    color: #4a5568;
  }
  .level-name {
    padding-top: 10px;
    font-weight: 600;
  }
  .level-name,
  .level-offers {
    grid-column: 1 / -1;
  }
  .level-offers {
    padding-bottom: 10px;
  }
}
</style>
