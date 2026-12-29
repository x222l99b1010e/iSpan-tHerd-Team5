using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	public class CartService : ICartService
	{
		// 每張沒付款、還沒出貨的訂單都會占住庫存，直到付款或過期自動取消
		private const int MaxUnpaidOrders = 5;
		private const string ItemNotFound = "購物車裡沒有這項商品，請重新整理";
		private const string CartChanged = "購物車的內容有變動，請確認後再結帳";

		private readonly tHerdDBContext _db;
		private readonly IOrderCalculationService _calculation;
		private readonly OrderPlacer _placer;
		private readonly IECPayService _ecpay;
		private readonly ShippingOptionsService _shipping;

		public CartService(tHerdDBContext db, IOrderCalculationService calculation, OrderPlacer placer, IECPayService ecpay, ShippingOptionsService shipping)
		{
			_db = db;
			_calculation = calculation;
			_placer = placer;
			_ecpay = ecpay;
			_shipping = shipping;
		}

		#region 購物車

		public async Task<CartDto> GetAsync(int userNumberId, string? couponCode, int? logisticsId, CancellationToken ct = default)
		{
			var cart = new CartDto { BlockedMessage = await _db.IsBlockedAsync(userNumberId, ct) ? MemberBlocks.CannotBuy : null };
			var rows = await ItemsOf(userNumberId).AsNoTracking()
				.OrderBy(i => i.CartItemId)
				.Select(i => new { i.CartItemId, SkuId = i.SkuId!.Value, i.Qty })
				.ToListAsync(ct);
			if (rows.Count == 0) return cart;

			var skuIds = rows.ConvertAll(r => r.SkuId);
			var skus = await _db.ProdProductSkus.AsNoTracking()
				.Where(s => skuIds.Contains(s.SkuId))
				.SelectSaleInfo(TaiwanTime.Now)
				.ToDictionaryAsync(s => s.SkuId, ct);
			var specs = await _db.ProdProductSkus.Where(s => skuIds.Contains(s.SkuId)).SpecNamesAsync(ct);
			var images = await MainImagesAsync(skus.Values.Select(s => s.ProductId).Distinct().ToList(), ct);
			cart.Items = rows.ConvertAll(r =>
			{
				var sku = skus[r.SkuId];
				return new CartItemDto
				{
					CartItemId = r.CartItemId,
					ProductId = sku.ProductId,
					SkuId = r.SkuId,
					ProductName = sku.ProductName,
					SkuName = specs[r.SkuId],
					ImageUrl = images.GetValueOrDefault(sku.ProductId),
					IsOnSale = sku.IsOnSale,
					ListPrice = sku.ListPrice,
					SalePrice = sku.Price,
					Quantity = r.Qty,
					StockQty = sku.SellableQty,
					DisabledReason = sku.WhyNot(r.Qty)
				};
			});

			var sellable = rows.Select(r => (Sku: skus[r.SkuId], r.Qty)).Where(x => x.Sku.WhyNot(x.Qty) == null);
			cart.Logistics = await LogisticsAsync(SkuSale.Kilograms(sellable), ct);
			// 會員選過的就照選的，不能寄也留著並說明原因；還沒選過時挑第一個能寄的
			var chosen = cart.Logistics.Find(l => l.LogisticsId == logisticsId) ?? cart.Logistics.Find(l => l.CanShip) ?? cart.Logistics.FirstOrDefault();
			cart.LogisticsId = chosen?.LogisticsId ?? 0;

			var amount = await _calculation.CalculateAsync(userNumberId,
				rows.ConvertAll(r => new OrderItemDto { SkuId = r.SkuId, Quantity = r.Qty }), couponCode, cart.LogisticsId, ct);
			var usable = amount.CouponOffers.Where(o => o.DiscountAmount > amount.Discount).ToList();
			cart.Amount = new CartAmountDto
			{
				// 售價比原價高的舊資料，不要顯示成負的優惠
				ListTotal = cart.Items.Where(i => i.IsValid).Sum(i => Math.Max(i.ListPrice, i.SalePrice) * i.Quantity),
				Subtotal = amount.Subtotal,
				Discount = amount.Discount,
				BrandDiscounts = amount.BrandDiscounts,
				Coupon = amount.Coupon,
				CouponMessage = amount.CouponMessage,
				ShippingFee = amount.ShippingFee,
				ShippingError = amount.ShippingError,
				Total = amount.Total,
				FreeShippingThreshold = amount.FreeShippingThreshold,
				NeedMoreForFreeShipping = amount.NeedMoreForFreeShipping,
				BetterCoupon = usable.Find(o => o.Gap == 0),
				NextCoupon = usable.Find(o => o.Gap > 0)
			};
			return cart;
		}

		public async Task UpdateQtyAsync(int userNumberId, int cartItemId, int qty, CancellationToken ct = default)
		{
			if (qty is < 1 or > SkuSale.MaxQtyPerItem) throw new UserFacingException($"數量需介於 1～{SkuSale.MaxQtyPerItem}");

			var item = await ItemsOf(userNumberId).Where(i => i.CartItemId == cartItemId).Select(i => new { i.SkuId, i.Qty }).FirstOrDefaultAsync(ct)
				?? throw new UserFacingException(ItemNotFound);
			// 庫存變少時仍然可以往下調，只擋增加
			if (qty > item.Qty)
			{
				var sku = await _db.ProdProductSkus.AsNoTracking().Where(s => s.SkuId == item.SkuId).SelectSaleInfo(TaiwanTime.Now).FirstAsync(ct);
				if (sku.WhyNot(qty) is { } problem) throw new UserFacingException(problem);
			}
			// 檢查完到這裡之間，另一個分頁可能已經移除
			var updated = await ItemsOf(userNumberId).Where(i => i.CartItemId == cartItemId).ExecuteUpdateAsync(set => set.SetProperty(i => i.Qty, qty), ct);
			if (updated == 0) throw new UserFacingException(ItemNotFound);
		}

		public async Task RemoveAsync(int userNumberId, int cartItemId, CancellationToken ct = default)
		{
			var removed = await ItemsOf(userNumberId).Where(i => i.CartItemId == cartItemId).ExecuteDeleteAsync(ct);
			if (removed == 0) throw new UserFacingException(ItemNotFound);
		}

		private IQueryable<OrdShoppingCartItem> ItemsOf(int userNumberId)
			=> _db.OrdShoppingCartItems.Where(i => i.Cart.UserNumberId == userNumberId && i.SkuId != null);

		// 和商品卡片同一張圖：停用或刪除的不顯示
		private async Task<Dictionary<int, string>> MainImagesAsync(List<int> productIds, CancellationToken ct)
		{
			var images = await _db.ProdProductImages.AsNoTracking()
				.Where(i => productIds.Contains(i.ProductId) && i.Img.IsActive && !i.Img.IsDeleted)
				.OrderByDescending(i => i.IsMain).ThenBy(i => i.OrderSeq).ThenBy(i => i.ImageId)
				.Select(i => new { i.ProductId, i.Img.FileUrl })
				.ToListAsync(ct);
			return images.GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.First().FileUrl);
		}

		private async Task<List<CartLogisticsDto>> LogisticsAsync(decimal kilograms, CancellationToken ct)
			=> (await _shipping.ListAsync(ct)).ConvertAll(l => new CartLogisticsDto(l.LogisticsId, $"{l.ShippingMethod}（{l.LogisticsName}）", ShippingRateDto.FeeFor(l.Rates, kilograms) != null));

		#endregion

		#region 結帳

		public async Task<CheckoutResultDto> CheckoutAsync(int userNumberId, CheckoutRequest request, CancellationToken ct = default)
		{
			if (request.CartItems is not { Count: > 0 } seen) throw new UserFacingException("購物車是空的");
			if (seen.Any(i => i is null)) throw new UserFacingException(CartChanged);
			var (name, phone, address) = CheckReceiver(request);
			if ((await _shipping.ListAsync(ct)).All(l => l.LogisticsId != request.LogisticsId)) throw new UserFacingException("請選擇配送方式");

			return await _db.InTransactionAsync(async () =>
			{
				// 鎖住這位會員的購物車。連按兩次時第二次要等第一次做完，那時商品已經移出購物車，不會多一張訂單
				await _db.Database.ExecuteSqlAsync($"SELECT CartId FROM ORD_ShoppingCart WITH (UPDLOCK, HOLDLOCK) WHERE UserNumberId = {userNumberId}", ct);
				var cart = await ItemsOf(userNumberId).AsNoTracking()
					.Select(i => new { i.CartItemId, SkuId = i.SkuId!.Value, i.Qty })
					.ToDictionaryAsync(i => i.SkuId, ct);
				if (cart.Count == 0) throw new UserFacingException("購物車是空的。如果剛才已經按過結帳，請到「我的訂單」付款");

				var unpaid = await _db.OrdOrders.CountAsync(o => o.UserNumberId == userNumberId && o.IsVisibleToMember && o.OrderStatusId != OrderStatuses.Cancelled
					&& ShippingStatuses.BeforeShipment.Contains(o.ShippingStatusId)
					&& (o.PaymentStatus == PaymentStatuses.Pending || o.PaymentStatus == PaymentStatuses.Failed), ct);
				if (unpaid >= MaxUnpaidOrders) throw new UserFacingException($"您已經有 {unpaid} 張訂單還沒付款，請先到「我的訂單」付款或取消，再重新下單");

				if (seen.DistinctBy(i => i.SkuId).Count() != seen.Count || seen.Any(i => cart.GetValueOrDefault(i.SkuId)?.Qty != i.Quantity))
					throw new UserFacingException(CartChanged);

				var (order, _) = await _placer.PlaceAsync(new OrderDraft
				{
					UserNumberId = userNumberId,
					Items = seen,
					ReceiverName = name,
					ReceiverPhone = phone,
					ReceiverAddress = address,
					LogisticsId = request.LogisticsId,
					CouponCode = request.CouponCode,
					ExpectedTotal = request.ExpectedTotal,
					StockUserId = AuditInfoDto.SystemUserId
				}, ct);

				// 只移出這次買的，沒有結帳的商品留著
				var bought = seen.ConvertAll(i => cart[i.SkuId].CartItemId);
				await _db.OrdShoppingCartItems.Where(i => bought.Contains(i.CartItemId)).ExecuteDeleteAsync(ct);

				return new CheckoutResultDto(order.OrderNo,
					_ecpay.CreatePaymentForm(order.OrderNo, OrderPaymentService.AmountOf(order), OrderPaymentService.ItemName));
			}, ct);
		}

		private static (string Name, string Phone, string Address) CheckReceiver(CheckoutRequest request)
		{
			const int maxName = 50;
			var name = request.ReceiverName?.Trim() ?? "";
			var phone = request.ReceiverPhone?.Trim() ?? "";
			var address = request.ReceiverAddress?.Trim() ?? "";
			if (name.Length == 0 || phone.Length == 0 || address.Length == 0) throw new UserFacingException("請填寫收件人姓名、電話與地址");
			if (name.Length > maxName) throw new UserFacingException($"收件人姓名最多 {maxName} 字");
			if ((UserProfileRules.CheckPhone(phone) ?? UserProfileRules.CheckAddress(address)) is { } problem) throw new UserFacingException(problem);
			return (name, phone, address);
		}

		#endregion
	}
}
