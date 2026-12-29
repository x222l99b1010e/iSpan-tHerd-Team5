<template>
  <DocumentPage title="條款和條件" intro="使用 tHerd 之前，請先看過這一頁。" updated="2026-12-29">
    <h2>一、這是什麼網站</h2>
    <p>
      tHerd 是練習網站開發的專題作品，不是真的在營業的商店。{{ DISCLAIMER }}
      網站上的訂單不會真的出貨，請不要用真實的信用卡付款。
    </p>

    <h2>二、會員帳戶</h2>
    <ul>
      <li>請填自己的信箱，並保管好密碼；帳戶裡的操作都算是您本人做的。</li>
      <li>可以隨時在會員中心刪除帳戶，刪除後不能復原。</li>
      <li>有洗版、盜用他人帳戶或攻擊網站的情形，帳戶會被停用。</li>
    </ul>

    <h2>三、商品與訂單</h2>
    <ul>
      <li>價格、折扣與庫存以送出訂單當下為準；放在購物車裡不會保留。</li>
      <li>還沒付款的訂單可以在「我的訂單」自己取消，沒有在期限內付款的會自動取消。</li>
      <li>退換貨的條件與流程請看<router-link :to="{ name: 'ReturnPolicy' }">退貨政策</router-link>。</li>
    </ul>

    <h2>四、優惠券與遊戲</h2>
    <ul>
      <li>優惠券的使用條件與期限寫在每張券上，不能折換現金。</li>
      <li>翻牌遊戲每天可以玩一次，用程式代玩或竄改成績，領到的券會被收回。</li>
    </ul>

    <h2>五、您發表的內容</h2>
    <p>商品評價請寫自己的使用經驗。含有廣告、個人資料、人身攻擊或違法內容時，我們會移除。</p>

    <h2>六、健康資訊</h2>
    <p>商品說明、健康文章與營養資料庫只供參考，不能取代醫師或營養師的建議。身體不舒服、懷孕或正在服藥，請先詢問醫療人員。</p>

    <h2>七、條款更新</h2>
    <p>
      條款有更動時會更新這一頁的日期。有任何疑問，請<router-link :to="{ name: 'TicketCreate' }">聯絡我們</router-link>；
      個人資料的處理方式請看<router-link :to="{ name: 'privacy' }">隱私政策</router-link>。
    </p>
  </DocumentPage>
</template>

<script setup>
import DocumentPage from '@/components/common/DocumentPage.vue'
import { DISCLAIMER } from '@/constants/site'
</script>
