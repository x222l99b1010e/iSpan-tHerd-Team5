using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.ORD;

namespace tHerdBackend.Tests.Support
{
	/// <summary>
	/// 建立測試用的會員、商品、優惠券與訂單。每個測試建立自己的，不共用，測試之間才不會互相影響。
	/// 名稱與代碼加上流水號，避免違反資料庫的不重複限制
	/// </summary>
	public sealed class TestData
	{
		public const int StaffId = 1;
		public const decimal ShippingFee = 80;

		private static int _sequence;

		private readonly TestDatabase _database;

		public TestData(TestDatabase database) => _database = database;

		private static int Next() => Interlocked.Increment(ref _sequence);

		private async Task<T> SaveAsync<T>(T entity) where T : class
		{
			await using var scope = _database.NewScope();
			scope.Db.Add(entity);
			await scope.Db.SaveChangesAsync();
			return entity;
		}

		/// <summary>跟註冊的會員一樣有會員角色，後台的會員管理找得到</summary>
		public async Task<int> MemberAsync(Action<AspNetUser>? change = null)
		{
			await using var scope = _database.NewScope();
			var number = Next();
			var member = new AspNetUser
			{
				Id = Guid.NewGuid().ToString(),
				LastName = "測試",
				FirstName = $"會員{number}",
				Gender = "女",
				MemberRankId = "MR001",
				Email = $"member{number}@example.com",
				UserName = $"member{number}@example.com",
				SecurityStamp = Guid.NewGuid().ToString(),
				IsActive = true,
				CreatedDate = TaiwanTime.Now,
				Roles = [await scope.Db.AspNetRoles.SingleAsync(r => r.Name == RoleNames.Member)]
			};
			change?.Invoke(member);
			scope.Db.AspNetUsers.Add(member);
			await scope.Db.SaveChangesAsync();
			return member.UserNumberId;
		}

		/// <summary>新增一個勾選了這些模組的角色，回傳角色名稱</summary>
		public async Task<string> RoleAsync(params string[] modules)
		{
			var role = await SaveAsync(SeedData.NewRole($"測試角色{Guid.NewGuid():N}"));
			await SetModulesAsync(role.Id, modules);
			return role.Name;
		}

		/// <summary>打開角色的模組設定，改成勾選這些模組後存檔</summary>
		public async Task SetModulesAsync(string roleId, params string[] modules)
		{
			await using var scope = _database.NewScope();
			var roles = scope.Get<IRoleAdminService>();
			var form = (await roles.GetModulesAsync(roleId))!;
			form.Modules = [.. modules];
			await roles.SaveModulesAsync(form);
		}

		/// <summary>登入後台、有這些角色的員工</summary>
		public static ClaimsPrincipal StaffWith(params string[] roles)
			=> new(new ClaimsIdentity(roles.Select(r => new Claim(ClaimTypes.Role, r)), "Test"));

		#region 商品與庫存

		/// <summary>上架中的商品與一個可以賣的規格，品牌有供應商、沒有折扣，還沒有庫存</summary>
		public async Task<ProdProductSku> SkuAsync(decimal price = 100, Action<ProdProductSku>? change = null)
		{
			var number = Next();
			var today = TaiwanTime.Today;
			var sku = new ProdProductSku
			{
				SpecCode = "標準",
				SkuCode = $"SKU{number}",
				UnitPrice = price,
				StartDate = today.AddDays(-1),
				IsActive = true,
				Product = new ProdProduct
				{
					ProductCode = $"P{number}",
					ProductName = $"測試商品{number}",
					IsPublished = true,
					Weight = 100,
					Creator = StaffId,
					CreatedDate = today,
					Brand = new SupBrand
					{
						BrandName = $"測試品牌{number}",
						BrandCode = $"B{number}",
						IsActive = true,
						CreatedDate = today,
						Supplier = new SupSupplier { SupplierName = $"測試供應商{number}", Phone = "02-12345678", Email = "supplier@example.com", IsActive = true, CreatedDate = today }
					}
				}
			};
			change?.Invoke(sku);
			return await SaveAsync(sku);
		}

		/// <summary>讓這個商品的品牌今天打折，rate 是 0.8 代表 8 折</summary>
		public static void Discount(ProdProductSku sku, decimal rate)
		{
			var today = DateOnly.FromDateTime(TaiwanTime.Today);
			var brand = sku.Product.Brand;
			(brand.DiscountRate, brand.IsDiscountActive, brand.StartDate, brand.EndDate) = (rate, true, today, today);
		}

		/// <summary>有庫存的商品；expireInDays 是幾天後到期，null 是沒有到期日</summary>
		public async Task<ProdProductSku> StockedSkuAsync(decimal price = 100, int qty = 10, int? expireInDays = null, Action<ProdProductSku>? change = null)
		{
			var sku = await SkuAsync(price, change);
			await StockInAsync(sku.SkuId, qty, expireInDays);
			return sku;
		}

		/// <summary>入庫一個新批號，回傳批號名稱</summary>
		public async Task<string> StockInAsync(int skuId, int qty, int? expireInDays = null)
		{
			await using var scope = _database.NewScope();
			var change = await scope.Get<IStockService>().StockInAsync(new StockInDto
			{
				SkuId = skuId,
				Qty = qty,
				ExpireDate = expireInDays is { } days ? TaiwanTime.Today.AddDays(days) : null
			}, StaffId);
			return change.Batches[0].BatchNumber;
		}

		/// <summary>規格的庫存與各批號的數量</summary>
		public async Task<Stock> StockOfAsync(int skuId)
		{
			await using var scope = _database.NewScope();
			var total = await scope.Db.ProdProductSkus.Where(s => s.SkuId == skuId).Select(s => s.StockQty).SingleAsync();
			var batches = await scope.Db.SupStockBatches.Where(b => b.SkuId == skuId).ToDictionaryAsync(b => b.BatchNumber, b => b.Qty);
			return new Stock(total, batches);
		}

		#endregion

		#region 優惠券

		/// <summary>進行中、折 100 元、每人限領一張的優惠券。threshold 是滿額門檻</summary>
		public async Task<MktCoupon> CouponAsync(string? threshold = null, Action<MktCoupon>? change = null)
		{
			var number = Next();
			var now = TaiwanTime.Now;
			var coupon = new MktCoupon
			{
				CouponName = $"測試優惠券{number}",
				CouponCode = $"TEST{number}",
				Status = "pActive",
				StartDate = now.AddDays(-1),
				EndDate = now.AddDays(1),
				DiscountAmount = 100,
				TotQty = 10,
				LeftQty = 10,
				UserLimit = 1,
				IsActive = true,
				Creator = StaffId,
				CreatedDate = now,
				Rule = new MktCouponRule { CouponType = "pmd", DefaultCondition = threshold, IsActive = true, Creator = StaffId, CreatedDate = now },
				Campaign = new MktCampaign
				{
					CampaignName = $"測試活動{number}",
					CampaignType = "coupon",
					Status = "cActive",
					StartDate = now.AddDays(-1),
					IsActive = true,
					Creator = StaffId,
					CreatedDate = now
				}
			};
			change?.Invoke(coupon);
			return await SaveAsync(coupon);
		}

		/// <summary>會員已經領到、還沒用的券</summary>
		public async Task<MktCoupon> OwnedCouponAsync(int member, string? threshold = null, Action<MktCoupon>? change = null)
		{
			var coupon = await CouponAsync(threshold, change);
			await ClaimedAsync(member, coupon, TaiwanTime.Now);
			return coupon;
		}

		/// <summary>會員在這個時間領到一張，還沒用</summary>
		public Task ClaimedAsync(int member, MktCoupon coupon, DateTime claimed)
			=> SaveAsync(new UserCouponWallet
			{
				UserNumberId = member,
				CouponId = coupon.CouponId,
				ClaimedDate = claimed,
				Status = WalletCoupons.Unused,
				DiscountAmount = coupon.DiscountAmount,
				DiscountPercent = coupon.DiscountPercent,
				Threshold = decimal.Parse(coupon.Rule?.DefaultCondition ?? "0")
			});

		public async Task<int> LeftQtyAsync(int couponId)
		{
			await using var scope = _database.NewScope();
			return await scope.Db.MktCoupons.Where(c => c.CouponId == couponId).Select(c => c.LeftQty).SingleAsync();
		}

		public async Task<List<UserCouponWallet>> WalletAsync(int couponId)
		{
			await using var scope = _database.NewScope();
			return await scope.Db.UserCouponWallets.AsNoTracking().Where(w => w.CouponId == couponId).ToListAsync();
		}

		#endregion

		#region 訂單

		/// <summary>運費固定的配送方式</summary>
		public Task<int> LogisticsAsync() => LogisticsAsync((0, null, ShippingFee, true));

		public async Task<int> LogisticsAsync(params (decimal Min, decimal? Max, decimal Fee, bool IsActive)[] rates)
			=> (await SaveAsync(new SupLogistic
			{
				ShippingMethod = "宅配",
				LogisticsName = $"測試物流{Next()}",
				IsActive = true,
				CreatedDate = TaiwanTime.Now,
				SupLogisticsRates = rates.Select(r => new SupLogisticsRate { WeightMin = r.Min, WeightMax = r.Max, ShippingFee = r.Fee, IsActive = r.IsActive }).ToList()
			})).LogisticsId;

		/// <summary>結帳頁只列出這幾家物流商</summary>
		public async Task CheckoutOptionsAsync(params int[] logisticsIds)
		{
			await using var scope = _database.NewScope();
			await scope.Db.SupLogistics.ExecuteUpdateAsync(set => set.SetProperty(l => l.IsCheckoutOption, l => logisticsIds.Contains(l.LogisticsId)));
		}

		public async Task<OrderDraft> DraftAsync(int member, string? couponCode = null, decimal? expectedTotal = null, params (int SkuId, int Qty)[] items)
			=> Draft(member, await LogisticsAsync(), couponCode, expectedTotal, items);

		public OrderDraft Draft(int member, int logisticsId, string? couponCode = null, decimal? expectedTotal = null, params (int SkuId, int Qty)[] items) => new()
		{
			UserNumberId = member,
			Items = items.Select(i => new OrderItemDto { SkuId = i.SkuId, Quantity = i.Qty }).ToList(),
			ReceiverName = "測試收件人",
			ReceiverPhone = "0900000000",
			ReceiverAddress = "測試地址",
			LogisticsId = logisticsId,
			CouponCode = couponCode,
			ExpectedTotal = expectedTotal,
			StockUserId = AuditInfoDto.SystemUserId
		};

		public async Task<(OrdOrder Order, CalculationResult Amount)> PlaceAsync(OrderDraft draft)
		{
			await using var scope = _database.NewScope();
			return await scope.Get<OrderPlacer>().PlaceAsync(draft);
		}

		/// <summary>已經成立的訂單，再改成測試要的樣子（例如已付款、下單日在三天前）</summary>
		public async Task<OrdOrder> OrderAsync(int member, (int SkuId, int Qty) item, string? couponCode = null, Action<OrdOrder>? change = null)
		{
			var (order, _) = await PlaceAsync(await DraftAsync(member, couponCode, null, item));
			if (change == null) return order;

			await using var scope = _database.NewScope();
			var saved = await scope.Db.OrdOrders.SingleAsync(o => o.OrderId == order.OrderId);
			change(saved);
			await scope.Db.SaveChangesAsync();
			return saved;
		}

		public async Task<OrdOrder> FindOrderAsync(int orderId)
		{
			await using var scope = _database.NewScope();
			return await scope.Db.OrdOrders.AsNoTracking().Include(o => o.OrdOrderAdjustments).Include(o => o.OrdOrderItemAdjustments).SingleAsync(o => o.OrderId == orderId);
		}

		/// <summary>付款狀態的修改紀錄，舊的在前</summary>
		public async Task<List<OrdPaymentStatusHistory>> PaymentHistoryAsync(int orderId)
		{
			await using var scope = _database.NewScope();
			return await scope.Db.OrdPaymentStatusHistories.AsNoTracking().Where(h => h.OrderId == orderId).OrderBy(h => h.PaymentHistoryId).ToListAsync();
		}

		public async Task<int> OrderCountAsync(params int[] members)
		{
			await using var scope = _database.NewScope();
			return await scope.Db.OrdOrders.CountAsync(o => members.Contains(o.UserNumberId));
		}

		#endregion

		/// <summary>在這個路徑的資料夾放一張圖片；沒有給路徑時不放在資料夾裡</summary>
		public async Task<SysAssetFile> ImageAsync(string? folder, Action<SysAssetFile>? change = null)
		{
			int? folderId = null;
			foreach (var name in folder?.Split('/') ?? [])
			{
				await using var scope = _database.NewScope();
				var current = await scope.Db.SysFolders.FirstOrDefaultAsync(f => f.ParentId == folderId && f.FolderName == name)
					?? await SaveAsync(new SysFolder { FolderName = name, ParentId = folderId, IsActive = true });
				folderId = current.FolderId;
			}
			var key = Guid.NewGuid().ToString("N");
			var image = new SysAssetFile
			{
				FileKey = key,
				FileUrl = $"/{key}.png",
				FileExt = "png",
				MimeType = "image/png",
				AltText = "測試圖片",
				CreatedDate = TaiwanTime.Now,
				IsActive = true,
				FolderId = folderId
			};
			change?.Invoke(image);
			return await SaveAsync(image);
		}

		#region 文章

		/// <summary>已發布、200 元的付費文章，文字有 text 這一段；buyer 是已經買過的會員</summary>
		public async Task<int> PaidArticleAsync(int? buyer = null, string text = "測試內容", Action<CntPage>? change = null)
		{
			var number = Next();
			var now = TaiwanTime.Now;
			var page = new CntPage
			{
				Title = $"測試付費文章{number}",
				Status = ArticleCodes.Published,
				IsPaidContent = true,
				Price = 200,
				CreatedDate = now,
				PublishedDate = now,
				PageType = new CntPageType { TypeName = $"測試分類{number}" },
				CntPageBlocks = [new CntPageBlock { BlockType = BlockCodes.RichText, Content = $"<p>{text}</p>", OrderSeq = 1, CreatedDate = now }],
				CntPageTags = [new CntPageTag { CreatedDate = now, Tag = new CntTag { TagName = $"測試標籤{number}", IsActive = true } }]
			};
			if (buyer is { } member)
				page.CntPurchases.Add(new CntPurchase
				{
					UserNumberId = member,
					IsPaid = true,
					UnitPrice = 200,
					PaymentMethod = "LINEPAY",
					PaymentStatus = PurchaseStatus.Paid,
					Currency = "TWD",
					CreatedDate = now
				});
			change?.Invoke(page);
			return (await SaveAsync(page)).PageId;
		}

		#endregion

		#region 營養

		public Task<CntAnalyte> AnalyteAsync(string? unit)
		{
			var number = Next();
			return SaveAsync(new CntAnalyte
			{
				AnalyteName = $"測試營養素{number}",
				DefaultUnit = unit,
				AnalyteCategory = new CntAnalyteCategory { CategoryName = $"測試營養素分類{number}" },
				Creator = StaffId,
				CreatedDate = TaiwanTime.Now
			});
		}

		/// <summary>有這些營養數值的食材，單位是營養素的預設單位</summary>
		public async Task<CntSample> FoodAsync(params (CntAnalyte Analyte, decimal? Per100g)[] values)
		{
			var number = Next();
			var now = TaiwanTime.Now;
			return await SaveAsync(new CntSample
			{
				IntegrationCode = $"F{number}",
				SampleName = $"測試食材{number}",
				Category = new CntFoodCategory { CategoryName = $"測試食品分類{number}" },
				DataType = new CntDataType { TypeName = $"測試資料類別{number}" },
				Creator = StaffId,
				CreatedDate = now,
				CntMeasurements = [.. values.Select(v => new CntMeasurement { AnalyteId = v.Analyte.AnalyteId, Unit = v.Analyte.DefaultUnit, ValuePer100g = v.Per100g, Creator = StaffId, CreatedDate = now })]
			});
		}

		#endregion
	}

	public record Stock(int Total, Dictionary<string, int> Batches)
	{
		public int this[string batchNumber] => Batches[batchNumber];
	}
}
