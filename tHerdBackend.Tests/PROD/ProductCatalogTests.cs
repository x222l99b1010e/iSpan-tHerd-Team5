using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.PROD;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.PROD
{
	/// <summary>商品卡片能不能直接加入購物車、有沒有售完，以及篩選欄列出的選項</summary>
	[Collection(DatabaseCollection.Name)]
	public class ProductCatalogTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 主規格有庫存時可以直接加入購物車()
		{
			var sku = await MainSkuAsync(s => { });
			await _data.StockInAsync(sku.SkuId, 1);

			var card = await CardAsync(sku.ProductId);

			Assert.Equal((sku.SkuId, false), (card.MainSkuId, card.IsSoldOut));
		}

		[Fact]
		public async Task 主規格賣完但還有其他規格時要去選規格()
		{
			var main = await MainSkuAsync(s => { });
			await _data.StockInAsync((await OtherSkuAsync(main)).SkuId, 1);

			var card = await CardAsync(main.ProductId);

			Assert.Equal((0, false), (card.MainSkuId, card.IsSoldOut));
		}

		[Fact]
		public async Task 不只一種規格可以買時要去選規格()
		{
			var main = await MainSkuAsync(s => { });
			await _data.StockInAsync(main.SkuId, 1);
			await _data.StockInAsync((await OtherSkuAsync(main)).SkuId, 1);

			var card = await CardAsync(main.ProductId);

			Assert.Equal((0, false), (card.MainSkuId, card.IsSoldOut));
		}

		[Fact]
		public async Task 只剩過期的批號算售完()
		{
			var main = await MainSkuAsync(s => { });
			await _data.StockInAsync(main.SkuId, 5, expireInDays: -1);

			var card = await CardAsync(main.ProductId);

			Assert.Equal((0, true), (card.MainSkuId, card.IsSoldOut));
		}

		[Fact]
		public async Task 有庫存但規格停售也算售完()
		{
			var main = await MainSkuAsync(s => s.EndDate = TaiwanTime.Today.AddDays(-1));
			await _data.StockInAsync(main.SkuId, 5);

			Assert.True((await CardAsync(main.ProductId)).IsSoldOut);
		}

		[Theory]
		[InlineData(860, 0.8, 688)]
		[InlineData(99, 0.85, 84)] // 84.15，和結帳一樣四捨五入到元
		[InlineData(1, 0.9, null)] // 四捨五入後沒有比較便宜
		[InlineData(860, null, null)]
		public async Task 品牌折扣時標示折後價(int price, double? rate, int? discounted)
		{
			var sku = await MainSkuAsync(s =>
			{
				s.UnitPrice = price;
				if (rate != null) TestData.Discount(s, (decimal)rate);
			});
			await _data.StockInAsync(sku.SkuId, 1);

			var card = await CardAsync(sku.ProductId);
			await using var scope = database.NewScope();
			var detail = (await scope.Get<IProductCatalogRepository>().GetDetailAsync(sku.ProductId))!;

			Assert.Equal((price, (decimal?)rate, (decimal?)discounted), (card.BillingPrice, card.BrandDiscountRate, card.DiscountedPrice));
			Assert.Equal(((decimal?)rate, (decimal?)discounted), (detail.BrandDiscountRate, Assert.Single(detail.Skus).DiscountedPrice));
		}

		[Fact]
		public async Task 停用的品牌沒有折扣()
		{
			var sku = await MainSkuAsync(s =>
			{
				TestData.Discount(s, 0.8m);
				s.Product.Brand.IsActive = false;
			});
			await _data.StockInAsync(sku.SkuId, 1);

			var card = await CardAsync(sku.ProductId);
			await using var scope = database.NewScope();
			var detail = (await scope.Get<IProductCatalogRepository>().GetDetailAsync(sku.ProductId))!;
			var (order, _) = await _data.PlaceAsync(await _data.DraftAsync(await _data.MemberAsync(), items: (sku.SkuId, 1)));

			Assert.Equal((null, null), (card.BrandDiscountRate, card.DiscountedPrice));
			Assert.Equal((false, null), (detail.IsBrandActive, detail.BrandDiscountRate));
			Assert.Equal(0, order.DiscountTotal);
		}

		[Fact]
		public async Task 篩選欄只列有上架商品的品牌()
		{
			var shown = await _data.SkuAsync();
			var hidden = await _data.SkuAsync(change: s => s.Product.IsPublished = false);

			await using var scope = database.NewScope();
			var brands = (await scope.Get<IProductCatalogRepository>().GetBrandsAsync()).ConvertAll(b => b.BrandId);

			Assert.Contains(shown.Product.BrandId, brands);
			Assert.DoesNotContain(hidden.Product.BrandId, brands);
		}

		[Fact]
		public async Task 篩選欄只列有上架商品用到的選項()
		{
			var attribute = await AttributeAsync("有人用", "只有下架商品用", "沒人用");
			var unused = await AttributeAsync("沒人用");
			await UseAsync(await _data.SkuAsync(), attribute, "有人用");
			await UseAsync(await _data.SkuAsync(change: s => s.Product.IsPublished = false), attribute, "只有下架商品用");

			await using var scope = database.NewScope();
			var attributes = await scope.Get<IProductCatalogRepository>().GetFilterAttributesAsync();

			Assert.Equal(["有人用"], attributes.Single(a => a.AttributeId == attribute.AttributeId).Options.Select(o => o.OptionName));
			Assert.DoesNotContain(attributes, a => a.AttributeId == unused.AttributeId);
		}

		[Fact]
		public async Task 分類列出上一層與有商品的下一層()
		{
			var top = await TypeAsync("上層", null);
			var filled = await TypeAsync("有商品", top);
			var nested = await TypeAsync("商品在更下層", top);
			var bottom = await TypeAsync("最下層", nested);
			await TypeAsync("沒有商品", top);
			var hidden = await TypeAsync("只有下架商品", top);
			await PutInAsync(filled, await _data.SkuAsync());
			await PutInAsync(bottom, await _data.SkuAsync());
			await PutInAsync(hidden, await _data.SkuAsync(change: s => s.Product.IsPublished = false));

			await using var scope = database.NewScope();
			var catalog = scope.Get<IProductCatalogRepository>();
			var category = (await catalog.GetCategoryAsync(top))!;

			Assert.Null(category.Parent);
			Assert.Equal([filled, nested], category.Children.Select(c => c.Id).Order());
			Assert.Equal(nested, (await catalog.GetCategoryAsync(bottom))!.Parent!.Id);
			Assert.Null(await catalog.GetCategoryAsync(-1));
		}

		[Fact]
		public async Task 最近瀏覽只列指定而且還在賣的商品()
		{
			var shown = await _data.SkuAsync();
			var hidden = await _data.SkuAsync(change: s => s.Product.IsPublished = false);
			await _data.SkuAsync();

			await using var scope = database.NewScope();
			var found = await scope.Get<ProductCatalogService>().SearchAsync(new ProductSearchDto { ProductIds = [hidden.ProductId, shown.ProductId] }, new ProductScope());

			Assert.Equal(shown.ProductId, Assert.Single(found.Items).ProductId);
		}

		[Theory]
		[InlineData("維他命", "維生素 C 1000 毫克", true)]
		[InlineData("維他命C", "維生素 C 1000 毫克", true)]
		[InlineData("綜合維他命", "女性複合維生素", true)]
		[InlineData("胺基酸", "支鏈氨基酸", true)]
		[InlineData("維他命D", "維生素 C 1000 毫克", false)]
		public async Task 用另一種說法也搜得到(string keyword, string name, bool isFound)
		{
			var sku = await _data.SkuAsync(change: s => s.Product.ProductName = $"{name} {s.Product.ProductCode}");

			await using var scope = database.NewScope();
			var found = await scope.Get<ProductCatalogService>().SearchAsync(new ProductSearchDto { Keyword = keyword, BrandIds = [sku.Product.BrandId] }, new ProductScope());

			Assert.Equal(isFound ? 1 : 0, found.Total);
		}

		[Fact]
		public async Task 關鍵字有很多同義詞時還是搜得到原本的寫法()
		{
			const string keyword = "綜合維他命胺基酸葡糖胺姜黃玻尿酸小紅莓瑪咖洗髮水沐浴乳潤髮乳護唇膏小孩寶寶";
			var sku = await _data.SkuAsync(change: s => s.Product.ProductName = $"{keyword} {s.Product.ProductCode}");

			await using var scope = database.NewScope();
			var found = await scope.Get<ProductCatalogService>().SearchAsync(new ProductSearchDto { Keyword = keyword, BrandIds = [sku.Product.BrandId] }, new ProductScope());

			Assert.Equal(sku.ProductId, Assert.Single(found.Items).ProductId);
		}

		private async Task<int> TypeAsync(string name, int? parent)
		{
			var type = new ProdProductTypeConfig { ProductTypeCode = $"T{Guid.NewGuid():N}"[..10], ProductTypeName = name, ParentId = parent, IsActive = true };
			await using var scope = database.NewScope();
			scope.Db.ProdProductTypeConfigs.Add(type);
			await scope.Db.SaveChangesAsync();
			return type.ProductTypeId;
		}

		private async Task PutInAsync(int type, ProdProductSku sku)
		{
			await using var scope = database.NewScope();
			scope.Db.ProdProductTypes.Add(new ProdProductType { ProductId = sku.ProductId, ProductTypeId = type, IsPrimary = true });
			await scope.Db.SaveChangesAsync();
		}

		[Fact]
		public async Task 主規格過了下架日時清單顯示還在賣的規格的價格()
		{
			var main = await MainSkuAsync(s => s.EndDate = TaiwanTime.Today.AddDays(-1));
			await _data.StockInAsync((await OtherSkuAsync(main, 900)).SkuId, 1);

			Assert.Equal(900, (await CardAsync(main.ProductId)).BillingPrice);
			Assert.Equal([main.ProductId], await FilteredAsync(main.ProductId, min: 800));
			Assert.Empty(await FilteredAsync(main.ProductId, max: 800));
		}

		private async Task<IEnumerable<int>> FilteredAsync(int productId, int? min = null, int? max = null)
		{
			await using var scope = database.NewScope();
			var query = new ProductSearchDto { ProductIds = [productId], MinPrice = min, MaxPrice = max, SortBy = "price" };
			return (await scope.Get<ProductCatalogService>().SearchAsync(query, new ProductScope())).Items.Select(p => p.ProductId);
		}

		private async Task<ProductCardDto> CardAsync(int productId)
		{
			await using var scope = database.NewScope();
			var found = await scope.Get<ProductCatalogService>().SearchAsync(new ProductSearchDto { Keyword = productId.ToString() }, new ProductScope());
			return found.Items.Single(p => p.ProductId == productId);
		}

		/// <summary>設成商品主規格的規格，還沒有庫存</summary>
		private async Task<ProdProductSku> MainSkuAsync(Action<ProdProductSku> change)
		{
			var sku = await _data.SkuAsync(change: change);
			await using var scope = database.NewScope();
			(await scope.Db.ProdProducts.FindAsync(sku.ProductId))!.MainSkuId = sku.SkuId;
			await scope.Db.SaveChangesAsync();
			return sku;
		}

		private async Task<ProdProductSku> OtherSkuAsync(ProdProductSku main, decimal price = 100)
		{
			var sku = new ProdProductSku
			{
				ProductId = main.ProductId,
				SpecCode = "另一種",
				SkuCode = $"{main.SkuCode}-2",
				UnitPrice = price,
				StartDate = main.StartDate,
				IsActive = true
			};
			await using var scope = database.NewScope();
			scope.Db.ProdProductSkus.Add(sku);
			await scope.Db.SaveChangesAsync();
			return sku;
		}

		private async Task<ProdAttribute> AttributeAsync(params string[] options)
		{
			var attribute = new ProdAttribute
			{
				AttributeName = $"測試屬性{Guid.NewGuid():N}"[..20],
				DataType = "select",
				ProdAttributeOptions = options.Select((name, i) => new ProdAttributeOption { OptionName = name, OptionValue = name, OrderSeq = i + 1 }).ToList()
			};
			await using var scope = database.NewScope();
			scope.Db.ProdAttributes.Add(attribute);
			await scope.Db.SaveChangesAsync();
			return attribute;
		}

		private async Task UseAsync(ProdProductSku sku, ProdAttribute attribute, string option)
		{
			await using var scope = database.NewScope();
			scope.Db.ProdProductAttributes.Add(new ProdProductAttribute
			{
				ProductId = sku.ProductId,
				AttributeId = attribute.AttributeId,
				AttributeOptionId = attribute.ProdAttributeOptions.Single(o => o.OptionName == option).AttributeOptionId,
			});
			await scope.Db.SaveChangesAsync();
		}
	}
}
