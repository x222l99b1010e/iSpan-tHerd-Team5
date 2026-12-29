<template>
  <DocumentPage title="退貨政策" intro="商品不符合期待或有問題時，請照下面的說明申請退換貨。" updated="2026-12-29">
    <h2>一、申請期限</h2>
    <p>從商品送達的隔天算起 7 天內（含例假日）都可以申請，特價品也一樣。期限會寫在訂單上，過了就不能再申請。</p>

    <h2>二、可以申請的情形</h2>
    <ul>
      <li>不想要了：商品、附件與贈品要完整。為了檢查而拆開外盒，可以退。</li>
      <li>商品破損、有瑕疵、缺件、寄錯或效期有問題：拆開或使用過也可以申請。</li>
    </ul>

    <h2>三、不能退貨的情形</h2>
    <p>有下面的情形時不能退貨，商品本身有瑕疵或寄錯的不在此限。</p>
    <ul>
      <li>已經食用或使用過。</li>
      <li>個人衛生用品（例如牙刷、牙線）已經拆封。</li>
      <li>收到之後才弄壞或弄髒。</li>
    </ul>

    <h2>四、怎麼申請</h2>
    <ol>
      <li>登入後到<router-link to="/orders">我的訂單</router-link>，在要退換的訂單按「申請退換貨」。</li>
      <li>選擇退款或補寄、要退換的商品與原因後送出。</li>
      <li>商品破損、有瑕疵或寄錯時，請再填一張<router-link :to="{ name: 'TicketCreate' }">客服表單</router-link>附上照片，並寫上訂單編號。</li>
      <li>審核結果與客服的說明會顯示在「我的訂單」的「退換貨申請」，不會另外寄信。要寄回商品時，請照客服的說明寄回。</li>
    </ol>

    <h2>五、寄回的運費</h2>
    <p>審核通過後，寄回商品的運費由我們負擔，不想要了而退貨也一樣。</p>

    <h2>六、退款</h2>
    <p>收到退回的商品並檢查後，約 3～5 個工作日退回原本付款的信用卡。實際入帳時間依發卡銀行而定。</p>
    <p>商品送達後才退貨的訂單，用掉的優惠券不會退還。</p>

    <h2>七、還有問題</h2>
    <p>請先看<router-link :to="{ name: 'FaqSearch' }">常見問題</router-link>，或填<router-link :to="{ name: 'TicketCreate' }">客服表單</router-link>問我們。</p>
  </DocumentPage>
</template>

<script setup>
import DocumentPage from '@/components/common/DocumentPage.vue'
</script>
