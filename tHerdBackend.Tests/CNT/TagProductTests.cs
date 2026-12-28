using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Services.CNT;
using tHerdBackend.Services.PROD;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.CNT
{
	/// <summary>後台管理標籤的商品；前台文章的標籤有上架中的商品才能按</summary>
	[Collection(DatabaseCollection.Name)]
	public class TagProductTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 加入商品後前台的標籤才能按()
		{
			var (page, tag) = await ArticleTagAsync();
			var product = await ProductAsync();
			Assert.False((await ArticleTagsAsync(page)).Single().HasProducts);

			Assert.Equal("已加入 1 個商品", await AddAsync(tag, product));
			Assert.True((await ArticleTagsAsync(page)).Single().HasProducts);
			Assert.Equal([product], await FrontProductsAsync(tag));

			Assert.Equal("已移除 1 個商品", await RemoveAsync(tag, product));
			Assert.False((await ArticleTagsAsync(page)).Single().HasProducts);
			Assert.Empty(await FrontProductsAsync(tag));
		}

		[Fact]
		public async Task 只有下架的商品時前台的標籤不能按()
		{
			var (page, tag) = await ArticleTagAsync();

			await AddAsync(tag, await ProductAsync(isPublished: false));

			Assert.False((await ArticleTagsAsync(page)).Single().HasProducts);
			Assert.Empty(await FrontProductsAsync(tag));
		}

		[Fact]
		public async Task 停用的標籤前台不顯示()
		{
			var (page, tag) = await ArticleTagAsync();
			await AddAsync(tag, await ProductAsync());

			await using (var scope = database.NewScope()) await scope.Get<ITagAdminService>().SetActiveAsync(tag, false);

			Assert.Empty(await ArticleTagsAsync(page));
			Assert.Empty(await FrontProductsAsync(tag));
		}

		[Fact]
		public async Task 清單分成已加入與還沒加入()
		{
			var (_, tag) = await ArticleTagAsync();
			var (added, other) = (await ProductAsync(), await ProductAsync());
			await AddAsync(tag, added);

			var (rows, counts) = await ListAsync(tag, TagProductFilter.Added);
			Assert.Equal([added], rows.Select(r => r.ProductId));
			Assert.Equal(1, counts[TagProductFilter.Added]);

			(rows, counts) = await ListAsync(tag, TagProductFilter.NotAdded, other.ToString());
			Assert.Contains(other, rows.Select(r => r.ProductId));
			Assert.All(rows, r => Assert.False(r.IsAdded));
			Assert.Equal(0, counts[TagProductFilter.Added]);
		}

		[Fact]
		public async Task 重複的與找不到的商品會略過並說明()
		{
			var (_, tag) = await ArticleTagAsync();
			var (added, other) = (await ProductAsync(), await ProductAsync());
			await AddAsync(tag, added);

			Assert.Equal("已加入 1 個商品\n1 個原本就在這個標籤裡\n1 個找不到，可能已經被刪除", await AddAsync(tag, added, other, other, int.MaxValue));
			Assert.Equal("沒有加入新的商品\n2 個原本就在這個標籤裡", await AddAsync(tag, added, other));
			Assert.Equal("這些商品已經不在這個標籤裡", await RemoveAsync(tag, await ProductAsync()));
		}

		[Fact]
		public async Task 同時加入同一個商品只會有一筆()
		{
			var (_, tag) = await ArticleTagAsync();
			var product = await ProductAsync();

			// 大家都停在讀這個商品，放開後同時往下做
			await using var productLocked = await Concurrently.LockAsync(database, $"UPDATE PROD_Product SET Weight = ISNULL(Weight, 0) + 1 WHERE ProductId = {product}");
			var adding = Concurrently.RunAsync(database, 8, (scope, _) => scope.Get<ITagAdminService>().AddProductsAsync(tag, [product]));
			await Concurrently.WaitForBlockedAsync(database, 8, adding);
			await productLocked.DisposeAsync();
			Assert.Equal(8, await adding);

			await using var scope = database.NewScope();
			Assert.Equal(1, await scope.Db.CntProductTags.CountAsync(t => t.TagId == tag && t.ProductId == product));
		}

		[Theory]
		[InlineData(0, "請先勾選商品")]
		[InlineData(101, "一次最多 100 個商品")]
		public async Task 一次的數量有限制(int count, string message)
		{
			var (_, tag) = await ArticleTagAsync();

			var error = await Assert.ThrowsAsync<UserFacingException>(() => AddAsync(tag, [.. Enumerable.Range(1, count)]));

			Assert.Equal(message, error.Message);
		}

		private async Task<(int Page, int Tag)> ArticleTagAsync()
		{
			var page = await _data.PaidArticleAsync();
			await using var scope = database.NewScope();
			return (page, await scope.Db.CntPageTags.Where(t => t.PageId == page).Select(t => t.TagId).SingleAsync());
		}

		private async Task<int> ProductAsync(bool isPublished = true)
			=> (await _data.SkuAsync(change: sku => sku.Product.IsPublished = isPublished)).ProductId;

		private async Task<string> AddAsync(int tag, params int[] products)
		{
			await using var scope = database.NewScope();
			return await scope.Get<ITagAdminService>().AddProductsAsync(tag, products);
		}

		private async Task<string> RemoveAsync(int tag, params int[] products)
		{
			await using var scope = database.NewScope();
			return await scope.Get<ITagAdminService>().RemoveProductsAsync(tag, products);
		}

		private async Task<(List<TagProductRowDto> Rows, Dictionary<string, int> Counts)> ListAsync(int tag, string tab, string? keyword = null)
		{
			await using var scope = database.NewScope();
			var (_, _, rows, counts) = await scope.Get<ITagAdminService>()
				.GetProductsAsync(new TagProductFilter { TagId = tag, Tab = tab, Keyword = keyword }, new ListQuery(0, 0, 100, null, null, false));
			return (rows, counts);
		}

		private async Task<List<ArticleTagDto>> ArticleTagsAsync(int page)
		{
			await using var scope = database.NewScope();
			return (await scope.Get<ArticleService>().FindAsync(page, null))!.Tags;
		}

		/// <summary>前台標籤頁的商品</summary>
		private async Task<List<int>> FrontProductsAsync(int tag)
		{
			await using var scope = database.NewScope();
			var products = await scope.Get<ProductCatalogService>().SearchAsync(new ProductSearchDto(), new ProductScope(TagId: tag));
			return products.Items.Select(p => p.ProductId).ToList();
		}
	}
}
