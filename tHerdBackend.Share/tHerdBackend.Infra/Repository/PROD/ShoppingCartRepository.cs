using Dapper;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;
using tHerdBackend.Core.DTOs.PROD.ord;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Infra.Repository.Common;

namespace tHerdBackend.Infra.Repository.PROD
{
    public class ShoppingCartRepository : BaseRepository, IShoppingCartRepository
    {
        /// <summary>購物車沒有設定上限時，最多幾項商品</summary>
        private const int DefaultMaxItems = 20;

        // 訪客編號由後端 /auth/guest 發，欄位是 varchar(50)
        private static readonly Regex SessionIdPattern = new("^[A-Za-z0-9-]{1,50}$", RegexOptions.Compiled);

        public ShoppingCartRepository(
            ISqlConnectionFactory factory,
            tHerdDBContext db)
            : base(factory, db)
        {
        }

        private sealed class CartRow
        {
            public int CartId { get; set; }
            public int? UserNumberId { get; set; }
            public int MaxItemsAllowed { get; set; }
        }

        private sealed class CartItemRow
        {
            public int CartItemId { get; set; }
            public int Qty { get; set; }
        }

        private static string? NormalizeSessionId(string? sessionId)
        {
            var s = sessionId?.Trim();
            return !string.IsNullOrEmpty(s) && SessionIdPattern.IsMatch(s) ? s : null;
        }

        /// <summary>單價從規格取。不合法的情況丟 UserFacingException，訊息可以直接給客人看</summary>
        public async Task AddAsync(AddToCartDto dto, int? userNumberId, CancellationToken ct = default)
        {
            if (dto.SkuId <= 0)
                throw new UserFacingException("請選擇商品規格");
            if (dto.Qty < 1 || dto.Qty > SkuSale.MaxQtyPerItem)
                throw new UserFacingException($"數量需介於 1～{SkuSale.MaxQtyPerItem}");

            var sessionId = userNumberId == null ? NormalizeSessionId(dto.SessionId) : null;
            if (userNumberId == null && sessionId == null)
                throw new UserFacingException("無法識別購物車，請重新整理頁面後再試");

            var now = TaiwanTime.Now;
            var sku = await _db.ProdProductSkus.AsNoTracking()
                .Where(s => s.SkuId == dto.SkuId)
                .SelectSaleInfo(now)
                .FirstOrDefaultAsync(ct);
            if (sku == null || !sku.IsOnSale)
                throw new UserFacingException("此商品目前無法購買");
            if (sku.WhyNot(dto.Qty) is { } problem)
                throw new UserFacingException(problem);

            var (conn, outerTran, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
            var ownTran = outerTran == null;
            var tran = outerTran ?? conn.BeginTransaction();

            try
            {
                // 1. 找購物車（鎖住，避免同時加入時建立兩台購物車或數量算錯）
                var cart = userNumberId != null
                    ? await conn.QueryFirstOrDefaultAsync<CartRow>(
                        @"SELECT CartId, UserNumberId, MaxItemsAllowed
                            FROM ORD_ShoppingCart WITH (UPDLOCK, HOLDLOCK)
                           WHERE UserNumberId = @UserNumberId",
                        new { UserNumberId = userNumberId }, tran)
                    : await conn.QueryFirstOrDefaultAsync<CartRow>(
                        @"SELECT CartId, UserNumberId, MaxItemsAllowed
                            FROM ORD_ShoppingCart WITH (UPDLOCK, HOLDLOCK)
                           WHERE SessionId = @SessionId",
                        new { SessionId = sessionId }, tran);

                // 這個訪客編號屬於會員的購物車（舊資料建立會員購物車時也存了訪客編號），訪客不能用
                if (userNumberId == null && cart?.UserNumberId != null)
                    throw new UserFacingException("請先登入會員後再加入購物車");

                if (cart == null)
                {
                    // 會員購物車不存訪客編號，避免和同一個瀏覽器的訪客購物車衝突
                    var newCartId = await conn.ExecuteScalarAsync<int>(
                        @"INSERT INTO ORD_ShoppingCart (UserNumberId, SessionId, MaxItemsAllowed, CreatedDate)
                          OUTPUT INSERTED.CartId
                          VALUES (@UserNumberId, @SessionId, @MaxItems, @Now)",
                        new { UserNumberId = userNumberId, SessionId = sessionId, MaxItems = DefaultMaxItems, Now = now }, tran);
                    cart = new CartRow { CartId = newCartId, UserNumberId = userNumberId, MaxItemsAllowed = DefaultMaxItems };
                }

                // 2. 已有相同 SKU 就加數量，否則新增一項
                var exist = await conn.QueryFirstOrDefaultAsync<CartItemRow>(
                    @"SELECT CartItemId, Qty FROM ORD_ShoppingCartItem
                       WHERE CartId = @CartId AND SkuId = @SkuId",
                    new { cart.CartId, dto.SkuId }, tran);

                if (exist != null)
                {
                    var newQty = exist.Qty + dto.Qty;
                    if (newQty > SkuSale.MaxQtyPerItem)
                        throw new UserFacingException($"同一商品最多 {SkuSale.MaxQtyPerItem} 件，購物車裡已有 {exist.Qty} 件");
                    if (sku.WhyNot(newQty) is { } shortage)
                        throw new UserFacingException($"{shortage}，購物車裡已有 {exist.Qty} 件");

                    await conn.ExecuteAsync(
                        @"UPDATE ORD_ShoppingCartItem
                             SET Qty = @Qty, UnitPrice = @UnitPrice, CreatedDate = @Now
                           WHERE CartItemId = @CartItemId",
                        new { exist.CartItemId, Qty = newQty, UnitPrice = sku.Price, Now = now }, tran);
                }
                else
                {
                    var maxItems = cart.MaxItemsAllowed > 0 ? cart.MaxItemsAllowed : DefaultMaxItems;
                    var itemCount = await conn.ExecuteScalarAsync<int>(
                        "SELECT COUNT(*) FROM ORD_ShoppingCartItem WHERE CartId = @CartId AND SkuId IS NOT NULL",
                        new { cart.CartId }, tran);
                    if (itemCount >= maxItems)
                        throw new UserFacingException($"購物車最多 {maxItems} 項商品");

                    await conn.ExecuteAsync(
                        @"INSERT INTO ORD_ShoppingCartItem (CartId, ProductId, SkuId, Qty, UnitPrice, CreatedDate)
                          VALUES (@CartId, @ProductId, @SkuId, @Qty, @UnitPrice, @Now)",
                        new { cart.CartId, sku.ProductId, dto.SkuId, dto.Qty, UnitPrice = sku.Price, Now = now }, tran);
                }

                // 3. 更新購物車修改時間
                await conn.ExecuteAsync(
                    "UPDATE ORD_ShoppingCart SET RevisedDate = @Now WHERE CartId = @CartId",
                    new { cart.CartId, Now = now }, tran);

                if (ownTran) tran.Commit();
            }
            catch
            {
                if (ownTran) tran.Rollback();
                throw;
            }
            finally
            {
                if (ownTran) tran.Dispose();
                if (needDispose) conn.Dispose();
            }
        }

        public Task MergeGuestCartAsync(string sessionId, int userNumberId, CancellationToken ct = default)
            => _db.InTransactionAsync(async () =>
            {
                // 會員還沒有購物車時，訪客那台直接改成會員的；已經有時把商品搬過去。
                // 超過品項上限也先留著，免得客人選的東西不見，購物車頁會再檢查庫存
                await _db.Database.ExecuteSqlAsync($@"
DECLARE @guest int = (SELECT CartId FROM ORD_ShoppingCart WITH (UPDLOCK, HOLDLOCK) WHERE SessionId = {sessionId} AND UserNumberId IS NULL);
IF @guest IS NULL RETURN;
DECLARE @member int = (SELECT CartId FROM ORD_ShoppingCart WITH (UPDLOCK, HOLDLOCK) WHERE UserNumberId = {userNumberId});
IF @member IS NULL
BEGIN
    UPDATE ORD_ShoppingCart SET UserNumberId = {userNumberId}, SessionId = NULL, RevisedDate = {TaiwanTime.Now} WHERE CartId = @guest;
    RETURN;
END;
UPDATE mine SET Qty = IIF(mine.Qty + theirs.Qty > {SkuSale.MaxQtyPerItem}, {SkuSale.MaxQtyPerItem}, mine.Qty + theirs.Qty)
  FROM ORD_ShoppingCartItem mine
  JOIN ORD_ShoppingCartItem theirs ON theirs.CartId = @guest AND theirs.SkuId = mine.SkuId
 WHERE mine.CartId = @member;
UPDATE theirs SET CartId = @member
  FROM ORD_ShoppingCartItem theirs
 WHERE theirs.CartId = @guest AND NOT EXISTS (SELECT 1 FROM ORD_ShoppingCartItem mine WHERE mine.CartId = @member AND mine.SkuId = theirs.SkuId);
DELETE FROM ORD_ShoppingCartItem WHERE CartId = @guest;
DELETE FROM ORD_ShoppingCart WHERE CartId = @guest;
UPDATE ORD_ShoppingCart SET RevisedDate = {TaiwanTime.Now} WHERE CartId = @member;", ct);
                return true;
            }, ct);

        /// <summary>會員看自己的購物車；訪客只看訪客編號對到的那一台，不能是會員的。沒有規格的舊項目不能買，購物車頁沒有列出來，也不算件數</summary>
        public async Task<int> CountAsync(int? userNumberId, string? sessionId, CancellationToken ct = default)
        {
            var session = userNumberId == null ? NormalizeSessionId(sessionId) : null;
            if (userNumberId == null && session == null) return 0;

            return await _db.OrdShoppingCartItems
                .Where(i => i.SkuId != null)
                .Where(i => userNumberId != null
                    ? i.Cart.UserNumberId == userNumberId
                    : i.Cart.SessionId == session && i.Cart.UserNumberId == null)
                .SumAsync(i => i.Qty, ct);
        }
    }
}
