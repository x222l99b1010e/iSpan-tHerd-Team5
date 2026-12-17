using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.PROD.ord;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Models;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.ORD;

// === 新增別名 (防止 AddToCartDto 命名衝突) ===
using OrdDto = tHerdBackend.Core.DTOs.ORD.AddToCartDto;
using ProdDto = tHerdBackend.Core.DTOs.PROD.ord.AddToCartDto;

using tHerdBackend.Core.Exceptions;

namespace tHerdBackend.SharedApi.Controllers.Module.ORD
{
	[ApiController]
	[Route("api/ord/cart")]
	public class CartController : ControllerBase
	{
		private readonly tHerdDBContext _context;
		private readonly IECPayService _ecpayService;
		private readonly IOrderCalculationService _calculationService;
		private readonly IShoppingCartRepository _cartRepository;
		private readonly ICurrentUser _currentUser;
		private readonly ICurrentUserService _current;
		private readonly UserManager<ApplicationUser>? _userManager;
		private readonly HttpClient _httpClient;
		private readonly ILogger<CartController> _logger;

		public CartController(
			tHerdDBContext context,
			IECPayService ecpayService,
			IOrderCalculationService calculationService,
			IShoppingCartRepository cartRepository,
			ICurrentUser currentUser,
			UserManager<ApplicationUser>? userManager,
			IHttpClientFactory httpClientFactory,
			ICurrentUserService current,
			ILogger<CartController> logger)
		{
			_logger = logger;
			_context = context;
			_ecpayService = ecpayService;
			_calculationService = calculationService;
			_cartRepository = cartRepository;
			_currentUser = currentUser;
			_userManager = userManager;
			_httpClient = httpClientFactory.CreateClient("InternalApi");
			_current = current;
		}

		// ---------------------------
		// ✅ 核心：統一取得登入/Session 資訊
		// ---------------------------
		private sealed class AuthContext
		{
			public bool IsAuthenticated { get; init; }
			public string? UserId { get; init; }
			public int? UserNumberId { get; init; }
			public string SessionId { get; init; } = "";
		}

		private async Task<(string Name, string Phone, string Address)?> GetReceiverFromProfileAsync()
		{
			if (_userManager == null) return null;

			var userId = _userManager.GetUserId(User);
			if (string.IsNullOrEmpty(userId)) return null;

			var u = await _userManager.Users.AsNoTracking()
				.Where(x => x.Id == userId)
				.Select(x => new
				{
					Name = (x.LastName ?? "") + (x.FirstName ?? ""),
					x.PhoneNumber,
					x.Address
				})
				.FirstOrDefaultAsync();

			if (u == null) return null;

			var name = (u.Name ?? "").Trim();
			var phone = (u.PhoneNumber ?? "").Trim();
			var addr = (u.Address ?? "").Trim();

			return (name, phone, addr);
		}

		private async Task<AuthContext> GetAuthContextAsync()
		{
			var sessionId = HttpContext?.Session?.Id ?? string.Empty;
			var isAuth = User?.Identity?.IsAuthenticated == true;

			string? userId = null;
			int? userNumberId = null;

			if (isAuth && _userManager != null)
			{
				userId = _userManager.GetUserId(User);
				if (!string.IsNullOrEmpty(userId))
				{
					userNumberId = await _userManager.Users.AsNoTracking()
						.Where(u => u.Id == userId)
						.Select(u => (int?)u.UserNumberId)
						.FirstOrDefaultAsync();
				}
			}

			return new AuthContext
			{
				IsAuthenticated = isAuth,
				UserId = userId,
				UserNumberId = userNumberId,
				SessionId = sessionId
			};
		}

		/// <summary>加入購物車（使用 PROD 的 Repository）</summary>
		[HttpPost("add")]
		[AllowAnonymous]
		public async Task<IActionResult> AddToCart([FromBody] ProdDto dto)
		{
			try
			{
				if (dto == null)
					return Ok(new { success = false, message = "請選擇商品規格" });

				// 會員編號只取登入資訊；單價由 Repository 從 SKU 取
				var auth = await GetAuthContextAsync();
				dto.UserNumberId = auth.UserNumberId;

				var cartId = await _cartRepository.AddShoppingCartAsync(dto);

				return Ok(new
				{
					success = true,
					message = "加入購物車成功",
					data = new
					{
						cartId,
						sessionId = auth.SessionId,
						isAuthenticated = auth.IsAuthenticated
					}
				});
			}
			catch (UserFacingException ex)
			{
				return Ok(new { success = false, message = ex.Message });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "加入購物車失敗 SkuId={SkuId}", dto?.SkuId);
				return Ok(new { success = false, message = "加入購物車時發生錯誤，請稍後再試" });
			}
		}

		/// <summary>取得購物車（ORD 模組，即時驗證庫存）</summary>
		[HttpGet("get")]
		[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
		public async Task<IActionResult> GetCart([FromQuery] string? sessionId)
		{
			try
			{
				var auth = await GetAuthContextAsync();
				if (!auth.IsAuthenticated || !auth.UserNumberId.HasValue)
				{
					return Ok(new { success = false, message = "請先登入會員" });
				}

				int userNumberId = auth.UserNumberId.Value;
				string currentSessionId = sessionId ?? auth.SessionId;

				var cart = await _context.OrdShoppingCarts
					.AsNoTracking()
					.FirstOrDefaultAsync(c => c.UserNumberId == userNumberId);

				if (cart == null)
				{
					return Ok(new
					{
						success = true,
						data = new
						{
							items = new List<object>(),
							total = 0m,
							canCheckout = false,
							invalidCount = 0
						}
					});
				}

				var cartItems = await _context.OrdShoppingCartItems
					.AsNoTracking()
					.Include(i => i.Sku)
					.ThenInclude(s => s.Product)
					.Where(i => i.CartId == cart.CartId)
					.ToListAsync();

				var items = cartItems.Select(i =>
				{
					var prod = i.Sku?.Product;
					var isAvailable = prod?.IsPublished == true && i.Sku?.IsActive == true;
					var isInStock = (i.Sku?.StockQty ?? 0) >= i.Qty;
					var disabledReason = !isAvailable ? "商品已下架" : !isInStock ? "庫存不足" : "";

					return new
					{
						cartItemId = i.CartItemId,
						productId = i.ProductId,
						skuId = i.SkuId,
						productName = prod?.ProductName ?? "商品已下架",
						skuName = i.Sku?.SpecCode ?? i.Sku?.SkuCode ?? "",
						unitPrice = i.Sku?.UnitPrice ?? i.UnitPrice,
						salePrice = i.Sku?.SalePrice ?? i.UnitPrice,
						quantity = i.Qty,
						stockQty = i.Sku?.StockQty ?? 0,
						isAvailable,
						isInStock,
						isValid = isAvailable && isInStock,
						disabledReason
					};
				}).ToList();

				var validItems = items.Where(i => i.isValid).ToList();
				var total = validItems.Sum(i => i.salePrice * i.quantity);
				var invalidCount = items.Count(i => !i.isValid);

				return Ok(new
				{
					success = true,
					data = new
					{
						items,
						total,
						canCheckout = invalidCount == 0,
						invalidCount
					}
				});
			}
			catch (Exception ex)
			{
				return Ok(new { success = false, message = ex.Message });
			}
		}

		/// <summary>更新數量（含所有權保護）</summary>
		[HttpPut("update/{cartItemId}")]
		[AllowAnonymous]
		public async Task<IActionResult> UpdateQuantity(int cartItemId, [FromBody] UpdateQtyDto dto)
		{
			try
			{
				var auth = await GetAuthContextAsync();

				var item = await _context.OrdShoppingCartItems
					.Include(ci => ci.Cart)
					.FirstOrDefaultAsync(ci =>
						ci.CartItemId == cartItemId &&
						(
							(auth.UserNumberId.HasValue && ci.Cart.UserNumberId == auth.UserNumberId) ||
							(!auth.UserNumberId.HasValue && ci.Cart.SessionId == auth.SessionId)
						));

				if (item == null)
					return Ok(new { success = false, message = "找不到商品（或無權存取）" });

				item.Qty = dto.Qty;
				await _context.SaveChangesAsync();

				return Ok(new { success = true, message = "更新成功" });
			}
			catch (Exception ex)
			{
				return Ok(new { success = false, message = ex.Message });
			}
		}

		/// <summary>刪除項目（含所有權保護）</summary>
		[HttpDelete("remove/{cartItemId}")]
		[AllowAnonymous]
		public async Task<IActionResult> RemoveItem(int cartItemId)
		{
			try
			{
				var auth = await GetAuthContextAsync();

				var item = await _context.OrdShoppingCartItems
					.Include(ci => ci.Cart)
					.FirstOrDefaultAsync(ci =>
						ci.CartItemId == cartItemId &&
						(
							(auth.UserNumberId.HasValue && ci.Cart.UserNumberId == auth.UserNumberId) ||
							(!auth.UserNumberId.HasValue && ci.Cart.SessionId == auth.SessionId)
						));

				if (item == null)
					return Ok(new { success = false, message = "找不到商品（或無權存取）" });

				_context.OrdShoppingCartItems.Remove(item);
				await _context.SaveChangesAsync();

				return Ok(new { success = true, message = "刪除成功" });
			}
			catch (Exception ex)
			{
				return Ok(new { success = false, message = ex.Message });
			}
		}

		/// <summary>計算金額（含運費、優惠券）</summary>
		[HttpPost("calculate")]
		[AllowAnonymous]
		public async Task<IActionResult> CalculateOrder([FromBody] CalculateOrderRequest request)
		{
			try
			{
				var auth = await GetAuthContextAsync();
				var result = await _calculationService.CalculateAsync(
					auth.UserNumberId,
					request.CartItems,
					request.CouponCode
				);

				return Ok(new { success = true, data = result });
			}
			catch (UserFacingException ex)
			{
				return Ok(new { success = false, message = ex.Message });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "試算訂單金額失敗");
				return Ok(new { success = false, message = "試算金額時發生錯誤，請稍後再試" });
			}
		}

		/// <summary>發送地址至 SUP</summary>
		[HttpPost("send-address")]
		[AllowAnonymous]
		public async Task<IActionResult> SendAddressToSUP([FromBody] ShippingAddressDto dto)
		{
			try
			{
				await Task.Delay(100);
				return Ok(new { success = true, message = "地址已傳送至 SUP 系統" });
			}
			catch (Exception ex)
			{
				return Ok(new { success = false, message = ex.Message });
			}
		}

		/// <summary>結帳</summary>
		[HttpPost("checkout")]
		[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
		public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request)
		{
			var auth = await GetAuthContextAsync();
			if (!auth.IsAuthenticated || !auth.UserNumberId.HasValue)
			{
				return Unauthorized(new { success = false, message = "請先登入會員" });
			}

			var profile = await GetReceiverFromProfileAsync();
			string receiverName = profile?.Name ?? string.Empty;
			string receiverPhone = profile?.Phone ?? string.Empty;
			string receiverAddr = profile?.Address ?? string.Empty;

			if (string.IsNullOrWhiteSpace(receiverName)) receiverName = request?.ReceiverName ?? "";
			if (string.IsNullOrWhiteSpace(receiverPhone)) receiverPhone = request?.ReceiverPhone ?? "";
			if (string.IsNullOrWhiteSpace(receiverAddr)) receiverAddr = request?.ReceiverAddress ?? "";

			if (string.IsNullOrWhiteSpace(receiverName) ||
				string.IsNullOrWhiteSpace(receiverPhone) ||
				string.IsNullOrWhiteSpace(receiverAddr))
			{
				return Ok(new
				{
					success = false,
					message = "收件資料不完整，請先到『我的帳戶』補齊姓名／電話／地址，或本次於結帳請求中暫時提供。"
				});
			}

			using var transaction = await _context.Database.BeginTransactionAsync();

			try
			{
				// 1) 驗證 SKU/庫存
				var skuIds = request.CartItems.Select(x => x.SkuId).ToList();
				var skus = await _context.ProdProductSkus
					.Include(s => s.Product)
					.Where(s => skuIds.Contains(s.SkuId))
					.ToDictionaryAsync(s => s.SkuId);

				var errorList = new List<string>();
				foreach (var item in request.CartItems)
				{
					if (!skus.TryGetValue(item.SkuId, out var sku))
					{
						errorList.Add($"商品不存在: SKU {item.SkuId}");
						continue;
					}
					if (sku.Product == null || !sku.Product.IsPublished)
						errorList.Add($"商品已下架: {sku.Product?.ProductName ?? "Unknown"}");
					else if (!sku.IsActive)
						errorList.Add($"此規格已停售: {sku.Product.ProductName}");
					else if (sku.StockQty < item.Quantity)
						errorList.Add($"庫存不足: {sku.Product.ProductName}（剩餘 {sku.StockQty}）");
				}

				if (errorList.Any())
				{
					await transaction.RollbackAsync();
					return Ok(new { success = false, errors = errorList });
				}

				// 2) 計算金額：單價、運費、折扣都由後端計算（CalculateAsync 會改用資料庫售價），不採用前端送來的金額
				var logisticsId = request.LogisticsId > 0 ? request.LogisticsId : 1000;
				var items = request.CartItems.Select(x => new OrderItemDto
				{
					SkuId = x.SkuId,
					Quantity = x.Quantity
				}).ToList();

				var calculation = await _calculationService.CalculateAsync(auth.UserNumberId, items, request.CouponCode, logisticsId);
				var priceBySku = items.GroupBy(x => x.SkuId).ToDictionary(g => g.Key, g => g.First().SalePrice);

				// 3) 取 PaymentConfig
				var paymentConfigId = await _context.OrdPaymentConfigs
					.Select(p => (int?)p.PaymentConfigId)
					.FirstOrDefaultAsync();

				if (paymentConfigId is null)
				{
					await transaction.RollbackAsync();
					return Ok(new { success = false, message = "尚未設定金流參數（OrdPaymentConfigs）" });
				}

				// 4) 產生訂單
				string orderNo = DateTime.Now.ToString("yyyyMMdd") +
								 DateTime.Now.ToString("HHmmssfff")[^7..];

				var order = new OrdOrder
				{
					OrderNo = orderNo,
					UserNumberId = auth.UserNumberId.Value,
					OrderStatusId = "pending",
					PaymentStatus = "pending",
					ShippingStatusId = "unshipped",
					Subtotal = calculation.Subtotal,
					DiscountTotal = calculation.Discount,
					ShippingFee = calculation.ShippingFee, // 和送綠界的總額一致，付款通知才比對得起來
					LogisticsId = logisticsId,
					PaymentConfigId = paymentConfigId.Value,
					ReceiverName = receiverName,
					ReceiverPhone = receiverPhone,
					ReceiverAddress = receiverAddr,
					HasShippingLabel = false,
					IsVisibleToMember = true,
					CreatedDate = DateTime.Now
				};

				_context.OrdOrders.Add(order);
				await _context.SaveChangesAsync(); // ← 保存訂單以取得 OrderId

				// 🔥 5) 明細 - 立即保存
				foreach (var it in request.CartItems)
				{
					_context.OrdOrderItems.Add(new OrdOrderItem
					{
						OrderId = order.OrderId,
						ProductId = it.ProductId,
						SkuId = it.SkuId,
						Qty = it.Quantity,
						UnitPrice = priceBySku[it.SkuId]
					});
				}
				// 🔥 關鍵：明細加入後立即保存
				await _context.SaveChangesAsync();

				// 6) 優惠（先找出 CouponId，避免觸發 CK）
				var appliedCode = calculation.AppliedCouponCode?.Trim();
				var sentCode = request.CouponCode?.Trim();
				var codeForAdjustment = !string.IsNullOrWhiteSpace(appliedCode) ? appliedCode
					: (!string.IsNullOrWhiteSpace(sentCode) && calculation.Discount > 0 ? sentCode : null);

				if (!string.IsNullOrWhiteSpace(codeForAdjustment) && calculation.Discount > 0)
				{
					int? couponId = null;

					if (request.CouponWalletId.HasValue)
					{
						var walletForAdj = await _context.UserCouponWallets
							.AsNoTracking()
							.SingleOrDefaultAsync(w => w.CouponWalletId == request.CouponWalletId.Value
													&& w.UserNumberId == auth.UserNumberId);
						couponId = walletForAdj?.CouponId;
					}

					if (!couponId.HasValue)
					{
						var couponRow = await _context.MktCoupons
							.AsNoTracking()
							.SingleOrDefaultAsync(c => c.CouponCode == codeForAdjustment);
						couponId = couponRow?.CouponId;
					}

					if (!couponId.HasValue)
					{
						await transaction.RollbackAsync();
						return Ok(new { success = false, message = "找不到對應的優惠券（CouponId），無法建立折扣調整。" });
					}

					_context.OrdOrderAdjustments.Add(new OrdOrderAdjustment
					{
						OrderId = order.OrderId,
						Kind = "coupon",
						Scope = "order",
						CouponId = couponId,
						Code = codeForAdjustment,
						Method = "fixed",
						DiscountRate = null,
						AdjustmentAmount = -calculation.Discount,
						CreatedDate = DateTime.Now,
						RevisedDate = DateTime.Now
					});

					await _context.SaveChangesAsync();
				}

				// 6.5) 核銷優惠券：有折扣就一定要核銷會員錢包裡的一張券，核銷不到就整筆不成立
				if (calculation.Discount > 0)
				{
					var walletCode = !string.IsNullOrWhiteSpace(appliedCode) ? appliedCode : sentCode;
					var walletQuery = from w in _context.UserCouponWallets
									  join c in _context.MktCoupons on w.CouponId equals c.CouponId
									  where w.UserNumberId == auth.UserNumberId
											&& w.Status == "unuse"
											&& c.CouponCode == walletCode
									  select w;
					if (request.CouponWalletId.HasValue)
						walletQuery = walletQuery.Where(w => w.CouponWalletId == request.CouponWalletId.Value);

					var walletId = await walletQuery
						.OrderBy(w => w.ClaimedDate)
						.Select(w => (int?)w.CouponWalletId)
						.FirstOrDefaultAsync();

					// 條件式更新：同一張券被兩筆結帳同時使用時，只有一筆會成功
					var now = DateTime.Now;
					var used = walletId.HasValue
						? await _context.UserCouponWallets
							.Where(w => w.CouponWalletId == walletId.Value && w.Status == "unuse")
							.ExecuteUpdateAsync(u => u
								.SetProperty(w => w.Status, "used")
								.SetProperty(w => w.UsedDate, now))
						: 0;

					if (used == 0)
					{
						await transaction.RollbackAsync();
						return Ok(new { success = false, message = "優惠券已使用或不屬於這個帳號，請重新選擇優惠券。" });
					}
				}

				// 7) 扣庫存：條件式更新（庫存夠才扣），兩人同時買最後一件時只有一筆成功，不足就整筆回滾
				foreach (var it in request.CartItems)
				{
					var qty = it.Quantity;
					var deducted = await _context.ProdProductSkus
						.Where(s => s.SkuId == it.SkuId && s.StockQty >= qty)
						.ExecuteUpdateAsync(u => u.SetProperty(s => s.StockQty, s => s.StockQty - qty));

					if (deducted == 0)
					{
						await transaction.RollbackAsync();
						return Ok(new { success = false, errors = new[] { $"庫存不足: SKU {it.SkuId}" } });
					}
				}

				// 8) 清空購物車
				await _context.Database.ExecuteSqlRawAsync(@"
                    DELETE ci FROM ORD_ShoppingCartItem ci
                    INNER JOIN ORD_ShoppingCart c ON ci.CartId = c.CartId
                    WHERE c.UserNumberId = {0}", auth.UserNumberId);

				// 9) 產生綠界表單
				var ecpayFormHtml = _ecpayService.CreatePaymentForm(
					orderNo,
					(int)Math.Round(calculation.Total),
					"tHerd商品"
				);

				// 🔥 Commit Transaction
				await transaction.CommitAsync();

				return Ok(new
				{
					success = true,
					message = "訂單建立成功",
					data = new
					{
						orderId = order.OrderId,
						orderNo,
						subtotal = calculation.Subtotal,
						shippingFee = calculation.ShippingFee,
						discount = calculation.Discount,
						total = calculation.Total
					},
					ecpayFormHtml
				});
			}
			catch (UserFacingException ex)
			{
				await transaction.RollbackAsync();
				return Ok(new { success = false, message = ex.Message });
			}
			catch (DbUpdateException ex)
			{
				await transaction.RollbackAsync();
				_logger.LogError(ex, "建立訂單寫入資料庫失敗");
				return Ok(new { success = false, message = "建立訂單失敗，請稍後再試" });
			}
			catch (Exception ex)
			{
				await transaction.RollbackAsync();
				_logger.LogError(ex, "建立訂單失敗");
				return Ok(new { success = false, message = "建立訂單失敗，請稍後再試" });
			}
		}
	}

	// ========================================
	// 🔥 DTO 定義
	// ========================================

	/// <summary>結帳請求</summary>
	public class CheckoutRequest
	{
		public List<CheckoutCartItemDto> CartItems { get; set; } = new();
		public string? ReceiverName { get; set; }
		public string? ReceiverPhone { get; set; }
		public string? ReceiverAddress { get; set; }
		public string? CouponCode { get; set; }
		public int LogisticsId { get; set; }
		public decimal ShippingFee { get; set; }
		public int? CouponWalletId { get; set; }
	}

	/// <summary>結帳購物車項目</summary>
	public class CheckoutCartItemDto
	{
		public int ProductId { get; set; }
		public int SkuId { get; set; }
		public string ProductName { get; set; } = "";
		public decimal SalePrice { get; set; }
		public int Quantity { get; set; }
	}

	/// <summary>更新數量</summary>
	public class UpdateQtyDto
	{
		public int Qty { get; set; }
	}

	/// <summary>計算訂單金額請求</summary>
	public class CalculateOrderRequest
	{
		public List<OrderItemDto> CartItems { get; set; } = new();
		public string? CouponCode { get; set; }
	}

	/// <summary>收件地址</summary>
	public class ShippingAddressDto
	{
		public string ReceiverName { get; set; } = "";
		public string ReceiverPhone { get; set; } = "";
		public string ReceiverAddress { get; set; } = "";
	}
}