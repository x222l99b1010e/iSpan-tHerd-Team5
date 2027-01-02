using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common.SYS;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.SUP
{
	/// <summary>品牌自己的 Logo 與重點說明旁的圖片</summary>
	[Collection(DatabaseCollection.Name)]
	public class BrandImageTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 前台顯示不出來的圖片不能選()
		{
			var shown = await _data.ImageAsync("品牌");
			var noUrl = await _data.ImageAsync("品牌", f => f.FileUrl = "");
			var localOnly = await _data.ImageAsync("品牌", f => f.FileUrl = "/uploads/a.png");
			var deleted = await _data.ImageAsync("品牌", f => f.IsDeleted = true);
			int[] ids = [shown.FileId, noUrl.FileId, localOnly.FileId, deleted.FileId];
			await using var scope = database.NewScope();

			var pickable = await scope.Db.SysAssetFiles.Where(f => ids.Contains(f.FileId)).ShowableImages().Select(f => f.FileId).ToListAsync();

			Assert.Equal([shown.FileId], pickable);
		}

		[Fact]
		public async Task 改品牌名稱和替代文字後圖片都還在()
		{
			var (brandId, logo, side) = await BrandAsync();

			await SaveAsync(brandId, form => form.BrandName = "改過的名稱" + brandId);
			await ChangeImageAsync(logo, f => f.AltText = "改過的文字");
			await ChangeImageAsync(side, f => f.AltText = "改過的文字");

			Assert.Equal((logo.FileUrl, logo.FileUrl, side.FileUrl), await ShownAsync(brandId));
		}

		[Fact]
		public async Task 停用前看得到還有幾個上架商品()
		{
			var shown = await _data.SkuAsync();
			var hidden = await _data.SkuAsync(change: s => s.Product.IsPublished = false);

			await using var scope = database.NewScope();
			var brands = scope.Get<IBrandAdminService>();

			Assert.Equal(1, (await brands.GetForEditAsync(shown.Product.BrandId))!.PublishedCount);
			Assert.Equal(0, (await brands.GetForEditAsync(hidden.Product.BrandId))!.PublishedCount);
		}

		[Fact]
		public async Task 移除之後前台不顯示()
		{
			var (brandId, _, _) = await BrandAsync();

			await SaveAsync(brandId, form => (form.LogoImgId, form.SideImgId) = (null, null));

			Assert.Equal((null, null, null), await ShownAsync(brandId));
		}

		[Fact]
		public async Task 停用或刪除的圖片前台不顯示()
		{
			foreach (var hide in new Action<SysAssetFile>[] { f => f.IsActive = false, f => f.IsDeleted = true })
			{
				var (brandId, logo, side) = await BrandAsync();

				await ChangeImageAsync(logo, hide);
				await ChangeImageAsync(side, hide);

				Assert.Equal((null, null, null), await ShownAsync(brandId));
			}
		}

		[Fact]
		public async Task 只能換成還在的圖片()
		{
			var (brandId, logo, side) = await BrandAsync();
			var deleted = (await _data.ImageAsync("SUP/Logo", f => f.IsDeleted = true)).FileId;
			var pdf = (await _data.ImageAsync("SUP/Logo", f => f.MimeType = "application/pdf")).FileId;

			foreach (var id in new[] { deleted, pdf, int.MaxValue })
			{
				Assert.Equal(nameof(BrandEditDto.LogoImgId), await RefusedAsync(brandId, form => form.LogoImgId = id));
				Assert.Equal(nameof(BrandEditDto.SideImgId), await RefusedAsync(brandId, form => form.SideImgId = id));
			}

			Assert.Equal((logo.FileUrl, logo.FileUrl, side.FileUrl), await ShownAsync(brandId));
		}

		[Fact]
		public async Task 圖片已經被刪除的品牌仍然可以改其他欄位()
		{
			var (brandId, logo, _) = await BrandAsync();
			await ChangeImageAsync(logo, f => f.IsDeleted = true);

			await SaveAsync(brandId, form => form.IsFeatured = false);

			await using var scope = database.NewScope();
			Assert.False((await scope.Get<IBrandAdminService>().GetForEditAsync(brandId))!.IsFeatured);
		}

		[Fact]
		public async Task 圖片管理列出用在哪個品牌欄位且不能刪除()
		{
			var (brandId, logo, side) = await BrandAsync();

			Assert.Equal(["品牌 Logo 1"], await UsagesAsync(logo));
			Assert.Equal(["品牌重點說明旁的圖片 1"], await UsagesAsync(side));
			await AsFilesAsync(files => Assert.ThrowsAsync<UserFacingException>(() => files.DeleteAsync([logo.FileId, side.FileId])));
			Assert.Equal((logo.FileUrl, logo.FileUrl, side.FileUrl), await ShownAsync(brandId));

			await SaveAsync(brandId, form => (form.LogoImgId, form.SideImgId) = (null, null));
			Assert.Empty(await UsagesAsync(logo));
			await AsFilesAsync(files => files.DeleteAsync([logo.FileId, side.FileId]));
		}

		[Fact]
		public async Task 品牌的圖片搬到別的資料夾後照樣顯示()
		{
			var (brandId, logo, side) = await BrandAsync();
			var folder = (await _data.ImageAsync("SUP/Banner")).FolderId!.Value;

			await AsFilesAsync(files => files.MoveAsync([logo.FileId, side.FileId], folder));

			await using var scope = database.NewScope();
			Assert.Equal(2, await scope.Db.SysAssetFiles.CountAsync(f => f.FolderId == folder && (f.FileId == logo.FileId || f.FileId == side.FileId)));
			Assert.Equal((logo.FileUrl, logo.FileUrl, side.FileUrl), await ShownAsync(brandId));
			await AsFilesAsync(files => Assert.ThrowsAsync<UserFacingException>(() => files.MoveAsync([logo.FileId], folder)));
		}

		/// <summary>有上架商品、賣出過、選好兩張圖片的精選品牌</summary>
		private async Task<(int BrandId, SysAssetFile Logo, SysAssetFile Side)> BrandAsync()
		{
			var sku = await _data.StockedSkuAsync(change: s => s.Product.Brand.IsFeatured = true);
			var brandId = sku.Product.BrandId;
			await _data.OrderAsync(await _data.MemberAsync(), (sku.SkuId, 1), change: o => o.PaymentStatus = PaymentStatuses.Paid);

			var (logo, side) = (await _data.ImageAsync("SUP/Logo"), await _data.ImageAsync("SUP/Accordion"));
			await SaveAsync(brandId, form => (form.LogoImgId, form.SideImgId) = (logo.FileId, side.FileId));
			return (brandId, logo, side);
		}

		/// <summary>打開編輯表單改掉幾欄再存檔</summary>
		private async Task SaveAsync(int brandId, Action<BrandEditDto> change)
		{
			await using var scope = database.NewScope();
			var brands = scope.Get<IBrandAdminService>();
			var form = (await brands.GetForEditAsync(brandId))!;
			change(form);
			await brands.SaveAsync(form, TestData.StaffId);
		}

		/// <summary>存不進去時，錯誤標在哪一欄</summary>
		private async Task<string?> RefusedAsync(int brandId, Action<BrandEditDto> change)
			=> (await Assert.ThrowsAsync<UserFacingException>(() => SaveAsync(brandId, change))).Field;

		private async Task ChangeImageAsync(SysAssetFile image, Action<SysAssetFile> change)
		{
			await using var scope = database.NewScope();
			change(await scope.Db.SysAssetFiles.SingleAsync(f => f.FileId == image.FileId));
			await scope.Db.SaveChangesAsync();
		}

		/// <summary>前台看到的圖片：精選品牌的 Logo、熱門品牌的 Logo、品牌頁重點說明旁的圖片</summary>
		private async Task<(string? Featured, string? TopSelling, string? Side)> ShownAsync(int brandId)
		{
			await using var scope = database.NewScope();
			var brands = scope.Get<IBrandCatalogRepository>();
			return ((await brands.GetFeaturedAsync()).Single(b => b.BrandId == brandId).LogoUrl,
				(await brands.GetTopSellingAsync(int.MaxValue)).Single(b => b.BrandId == brandId).LogoUrl,
				(await brands.GetPageAsync(brandId))!.SideImageUrl);
		}

		private Task<List<string>> UsagesAsync(SysAssetFile image)
			=> AsFilesAsync(async files => (await files.GetFormAsync(image.FileId))!.Usages);

		private async Task<T> AsFilesAsync<T>(Func<SysAssetFileService, Task<T>> work)
		{
			await using var scope = database.NewScope();
			return await work(new SysAssetFileService(scope.Db, new FakeUploads()));
		}
	}
}
