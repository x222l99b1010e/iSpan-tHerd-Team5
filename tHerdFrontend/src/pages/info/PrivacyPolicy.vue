<template>
  <DocumentPage title="隱私政策" intro="說明 tHerd 會留下哪些資料、用在哪裡，以及怎麼刪除。" updated="2026-12-29">
    <h2>一、會留下哪些資料</h2>
    <ul>
      <li><strong>帳戶：</strong>姓名、信箱、電話、性別，以及您自己填的生日、地址與大頭貼。密碼經過加密處理，我們看不到原本的內容。</li>
      <li><strong>訂單：</strong>買了什麼、收件人的姓名、電話與地址、付款結果。信用卡號直接填在付款公司的網頁，不會經過 tHerd。</li>
      <li><strong>使用紀錄：</strong>商品評價、收藏、優惠券、遊戲成績、買過的文章、客服工單與聊天內容，以及最後一次登入的時間。</li>
    </ul>

    <h2>二、用在哪裡</h2>
    <p>用來處理訂單、退換貨與客服問題、寄送帳戶相關的信件，以及計算會員等級。不會賣給別人，也沒有放追蹤您瀏覽行為的分析或廣告程式。</p>
    <p>在頁尾填的信箱只用來寄一封最新優惠，寄完不會留下來。</p>

    <h2>三、存在您瀏覽器裡的資料</h2>
    <div class="table-responsive">
      <table class="table align-middle">
        <thead>
          <tr>
            <th>資料</th>
            <th>用途</th>
            <th>保留多久</th>
          </tr>
        </thead>
        <tbody>
          <tr>
            <td>登入 cookie</td>
            <td>重新整理後還是登入的狀態</td>
            <td>勾選「保持登入」時 14 天，否則關掉瀏覽器就清除</td>
          </tr>
          <tr>
            <td>會員代號</td>
            <td>讓同一個瀏覽器的其他分頁知道已經登入或登出</td>
            <td>登出時清除</td>
          </tr>
          <tr>
            <td>訪客購物車 cookie</td>
            <td>還沒登入時，記得購物車裡的商品</td>
            <td>30 天</td>
          </tr>
          <tr>
            <td>最近看過的商品</td>
            <td>顯示在商品頁下方，只存在您的裝置上</td>
            <td>登出時清除</td>
          </tr>
          <tr>
            <td>訪客的客服對話代號</td>
            <td>還沒登入時，重新整理後還看得到剛才的對話</td>
            <td>關掉分頁就清除</td>
          </tr>
          <tr>
            <td>今日不再顯示的廣告</td>
            <td>當天不再跳出彈出廣告</td>
            <td>隔天失效</td>
          </tr>
        </tbody>
      </table>
    </div>
    <p>這些都是網站運作要用的，本站沒有用來追蹤您的 cookie。</p>

    <h2>四、會用到的外部服務</h2>
    <ul>
      <li>Google：用 Google 帳號登入，以及「我不是機器人」的檢查。</li>
      <li>綠界、LINE Pay：付款。</li>
      <li>Cloudinary：存放圖片，包含您上傳的大頭貼與附件。</li>
      <li>Unsplash：健康中心上方的背景照片。</li>
      <li>iHerb：部分商品圖片。</li>
      <li>YouTube、Vimeo：文章裡的影片。</li>
    </ul>
    <p>使用這些功能時，資料也會依他們自己的隱私政策處理。</p>

    <h2>五、查看、修改與刪除</h2>
    <p>
      登入後可以在會員中心查看與修改自己的資料，也可以刪除帳戶。刪除後，姓名、信箱、電話、生日、地址、大頭貼、
      收藏與購物車都會清掉；訂單與退換貨是交易紀錄，連同當時的收件資料會保留。
      即時客服的對話不會跟著刪除，最多保留 180 天。
    </p>
    <p>有任何疑問，請<router-link :to="{ name: 'TicketCreate' }">聯絡我們</router-link>。</p>
  </DocumentPage>
</template>

<script setup>
import DocumentPage from '@/components/common/DocumentPage.vue'
</script>
