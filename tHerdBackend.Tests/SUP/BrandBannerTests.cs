using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.SUP.BrandLayout;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.SUP
{
	/// <summary>品牌版面的橫幅圖片</summary>
	[Collection(DatabaseCollection.Name)]
	public class BrandBannerTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 顯示不出來的橫幅不能新選_原本用的不擋而且看得出前台沒顯示()
		{
			var brandId = (await _data.SkuAsync()).Product.BrandId;
			var image = await _data.ImageAsync("SUP/Banner");
			var localOnly = await _data.ImageAsync("SUP/Banner", f => f.FileUrl = "/uploads/a.png");

			await using var scope = database.NewScope();
			var layouts = scope.Get<IBrandLayoutService>();
			var form = (await layouts.PrepareNewAsync(brandId, BrandLayoutSource.Blank, null))!;
			form.Blocks = [new BrandLayoutBlockDto { Type = BrandBlockTypes.Banner, FileId = localOnly.FileId }];
			Assert.Equal("Blocks[0].FileId", Assert.Single((await layouts.SaveAsync(form, TestData.StaffId)).Errors).Field);

			form.Blocks[0].FileId = image.FileId;
			var (layoutId, errors) = await layouts.SaveAsync(form, TestData.StaffId);
			Assert.Empty(errors);
			Assert.False((await layouts.GetForEditAsync(brandId, layoutId))!.Blocks[0].IsHidden);

			await scope.Db.SysAssetFiles.Where(f => f.FileId == image.FileId).ExecuteUpdateAsync(set => set.SetProperty(f => f.IsActive, false));
			var saved = (await layouts.GetForEditAsync(brandId, layoutId))!;
			Assert.True(saved.Blocks[0].IsHidden);
			Assert.Empty((await layouts.SaveAsync(saved, TestData.StaffId)).Errors);
		}
	}
}
