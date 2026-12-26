using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.DTOs.SUP.BrandLayout;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.CNT;
using tHerdBackend.Services.Common.SYS;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.SYS
{
	/// <summary>停用的圖片在文章與品牌版面不顯示；放在文字裡的圖片也算「用在」</summary>
	[Collection(DatabaseCollection.Name)]
	public class HiddenImageTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 停用的圖片區塊與封面不顯示而重新啟用就恢復()
		{
			var (first, second) = (await ImageAsync(), await ImageAsync());
			var page = await ArticleAsync(Picture(first), Picture(second));
			Assert.Equal((first.FileUrl, $"{first.FileUrl},{second.FileUrl}"), await ReadAsync(page));

			await SetActiveAsync(false, first);
			Assert.Equal((second.FileUrl, second.FileUrl), await ReadAsync(page));

			await SetActiveAsync(false, second);
			Assert.Equal((null, ""), await ReadAsync(page));

			await SetActiveAsync(true, first, second);
			Assert.Equal((first.FileUrl, $"{first.FileUrl},{second.FileUrl}"), await ReadAsync(page));
		}

		[Fact]
		public async Task 文章文字裡只拿掉停用的圖片其他照樣顯示()
		{
			var (off, on) = (await ImageAsync(), await ImageAsync());
			const string outside = "<img src=\"https://example.com/other.png\" alt=\"\">";
			var page = await ArticleAsync(Text($"<p>前面{Img(off)}中間{Img(on)}{outside}後面</p>"));

			await SetActiveAsync(false, off);

			Assert.Equal($"<p>前面中間{Img(on)}{outside}後面</p>", (await ReadAsync(page)).Blocks);
		}

		[Fact]
		public async Task 網址裡有特殊符號或大小寫不同也認得()
		{
			var image = await ImageAsync(f => f.FileUrl = $"https://example.com/{f.FileKey}.png?a=1&b=2");
			var page = await ArticleAsync(Text($"<p><img alt='>' src='{image.FileUrl.Replace("&", "&amp;").Replace("example", "EXAMPLE")}'>文字</p>"));
			Assert.Equal(["文章 1"], await UsagesAsync(image));

			await SetActiveAsync(false, image);

			Assert.Equal("<p>文字</p>", (await ReadAsync(page)).Blocks);
		}

		[Fact]
		public async Task 同一個網址還有一筆能用就照樣顯示()
		{
			var image = await ImageAsync();
			await ImageAsync(f => (f.FileUrl, f.IsActive, f.IsDeleted) = (image.FileUrl, false, true));
			var page = await ArticleAsync(Text($"<p>{Img(image)}</p>"));

			Assert.Equal($"<p>{Img(image)}</p>", (await ReadAsync(page)).Blocks);
		}

		[Fact]
		public async Task 品牌版面與舊的重點說明不顯示停用的圖片()
		{
			var brand = await BrandAsync();
			var image = await ImageAsync();
			await AddAsync(new SupBrandAccordionContent { BrandId = brand, ContentTitle = "重點", Content = $"<p>說明{Img(image)}</p>", IsActive = true, CreatedDate = TaiwanTime.Now });
			var layout = await LayoutAsync(brand, Block(BrandBlockTypes.Article, $"<p>文章{Img(image)}</p>"), Block(BrandBlockTypes.Accordion, $"<p>重點{Img(image)}</p>"));

			await SetActiveAsync(false, image);

			Assert.Equal(["<p>說明</p>"], (await PublishedAsync(brand)).Highlights.Single().Items);
			await OnLayoutsAsync(async layouts => { await layouts.ActivateAsync(brand, layout, TestData.StaffId); return true; });
			Assert.Equal(["<p>文章</p>", "<p>重點</p>"], (await PublishedAsync(brand)).Blocks.Select(b => b.Content));

			await SetActiveAsync(true, image);
			Assert.Equal([$"<p>文章{Img(image)}</p>", $"<p>重點{Img(image)}</p>"], (await PublishedAsync(brand)).Blocks.Select(b => b.Content));
		}

		[Fact]
		public async Task 放在文字裡的圖片算使用中而且不能刪除()
		{
			var image = await ImageAsync();
			var brand = await BrandAsync();
			await ArticleAsync(Text($"<p>{Img(image)}{Img(image)}</p>"), Text("<p>沒有圖片</p>"));
			await ArticleAsync(Text($"<p>{Img(image)}</p>"), Picture(image));
			await AddAsync(new SupBrandArticle { BrandId = brand, ImgId = image.FileId, ContentTitle = "舊文章", Content = $"<p>{Img(image)}</p>", IsActive = true, CreatedDate = TaiwanTime.Now });
			await AddAsync(new SupBrandAccordionContent { BrandId = brand, ContentTitle = "重點", Content = $"<p>{Img(image)}</p>", IsActive = true, CreatedDate = TaiwanTime.Now });

			Assert.Equal(["品牌內容 2", "文章 3"], await UsagesAsync(image));
			await OnFilesAsync(files => Assert.ThrowsAsync<UserFacingException>(() => files.DeleteAsync([image.FileId])));
		}

		[Fact]
		public async Task 只在沒啟用的版面當橫幅也算使用中()
		{
			var (banner, brand) = (await ImageAsync(), await BrandAsync());
			var layout = await LayoutAsync(brand, new BrandLayoutBlockDto { Type = BrandBlockTypes.Banner, FileId = banner.FileId });
			Assert.Equal(["沒啟用的品牌版面 1"], await UsagesAsync(banner));

			await OnLayoutsAsync(async layouts => { await layouts.ActivateAsync(brand, layout, TestData.StaffId); return true; });
			Assert.Equal(["品牌橫幅 1"], await UsagesAsync(banner));
		}

		[Fact]
		public async Task 後台文章標出有停用圖片的區塊()
		{
			var (off, on) = (await ImageAsync(), await ImageAsync());
			var page = await ArticleAsync(Picture(off), Picture(on), Text($"<p>{Img(off)}</p>"), Text($"<p>{Img(on)}</p>"));

			await SetActiveAsync(false, off);

			await using var scope = database.NewScope();
			var blocks = await scope.Get<IArticleBlockAdminService>().GetListAsync(page);
			Assert.Equal([true, false, true, false], blocks.Select(b => b.HasHiddenImage));
			Assert.Equal(off.FileUrl, blocks[0].ImageUrl);
		}

		private Task<SysAssetFile> ImageAsync(Action<SysAssetFile>? change = null) => _data.ImageAsync("CNT/PageBlocks", f =>
		{
			f.FileUrl = $"https://example.com/{f.FileKey}.png";
			change?.Invoke(f);
		});

		private static string Img(SysAssetFile image) => $"<img src=\"{image.FileUrl}\" alt=\"\">";

		private static CntPageBlock Picture(SysAssetFile image) => new() { BlockType = BlockCodes.Image, ImgId = image.FileId, Content = image.FileUrl };

		private static CntPageBlock Text(string html) => new() { BlockType = BlockCodes.RichText, Content = html };

		private Task<int> ArticleAsync(params CntPageBlock[] blocks) => _data.PaidArticleAsync(change: page =>
		{
			(page.IsPaidContent, page.Price) = (false, 0);
			for (var i = 0; i < blocks.Length; i++) (blocks[i].OrderSeq, blocks[i].CreatedDate) = (i, TaiwanTime.Now);
			page.CntPageBlocks = blocks;
		});

		/// <summary>前台看到的：清單上的封面，與文章裡各區塊的內容</summary>
		private async Task<(string? Cover, string Blocks)> ReadAsync(int page)
		{
			await using var scope = database.NewScope();
			var articles = scope.Get<ArticleService>();
			var article = (await articles.FindAsync(page, null))!;
			var card = (await articles.SearchAsync(null, article.Title, 1, 10)).Items.Single(a => a.PageId == page);
			return (card.CoverImage, string.Join(',', article.Blocks.Select(b => b.Content)));
		}

		private async Task<int> BrandAsync() => (await _data.SkuAsync()).Product.BrandId;

		private static BrandLayoutBlockDto Block(string type, string html) => new() { Type = type, Title = "標題", Content = html };

		private Task<int> LayoutAsync(int brand, params BrandLayoutBlockDto[] blocks) => OnLayoutsAsync(async layouts =>
		{
			var (id, errors) = await layouts.SaveAsync(new BrandLayoutEditDto { BrandId = brand, LayoutVersion = "v1.0", Blocks = [.. blocks] }, TestData.StaffId);
			Assert.Empty(errors);
			return id;
		});

		private Task<BrandPageLayoutDto> PublishedAsync(int brand) => OnLayoutsAsync(layouts => layouts.GetPublishedAsync(brand));

		private async Task<T> OnLayoutsAsync<T>(Func<IBrandLayoutService, Task<T>> work)
		{
			await using var scope = database.NewScope();
			return await work(scope.Get<IBrandLayoutService>());
		}

		private async Task AddAsync(object entity)
		{
			await using var scope = database.NewScope();
			scope.Db.Add(entity);
			await scope.Db.SaveChangesAsync();
		}

		private Task SetActiveAsync(bool isActive, params SysAssetFile[] images)
			=> OnFilesAsync(files => files.SetActiveAsync([.. images.Select(f => f.FileId)], isActive));

		private Task<List<string>> UsagesAsync(SysAssetFile image)
			=> OnFilesAsync(async files => (await files.GetFormAsync(image.FileId))!.Usages);

		private async Task<T> OnFilesAsync<T>(Func<SysAssetFileService, Task<T>> work)
		{
			await using var scope = database.NewScope();
			return await work(new SysAssetFileService(scope.Db, new FakeUploads()));
		}
	}
}
