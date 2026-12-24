using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common.SYS;
using tHerdBackend.Services.USER;
using tHerdBackend.SYS.Rcl.Areas.SYS.Controllers;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.SYS
{
	/// <summary>各模組共用的選圖、上傳、圖片資訊：只能用自己模組的資料夾</summary>
	[Collection(DatabaseCollection.Name)]
	public class ImageAccessTests(TestDatabase database)
	{
		private const string OldText = "原本的文字";
		private const string NewText = "改過的文字";

		private readonly TestData _data = new(database);
		private readonly FakeUploads _uploads = new();

		[Fact]
		public async Task 只能看與修改自己模組資料夾裡的圖片()
		{
			var role = await _data.RoleAsync("PROD", "CNT");

			foreach (var own in new[] { "PROD/Products", "CNT/PageBlocks" }) Assert.Equal(NewText, await EditAsync(own, role));
			foreach (var other in new[] { "SUP/Logo", "SYS/System", null }) Assert.Equal(OldText, await EditAsync(other, role));
		}

		[Fact]
		public async Task 更下層的資料夾看最上層是哪個模組()
		{
			var role = await _data.RoleAsync("SUP");

			Assert.Equal(NewText, await EditAsync("SUP/Logo/PROD", role));
			Assert.Equal(OldText, await EditAsync("PROD/Products/SUP", role));
		}

		[Fact]
		public async Task 有系統模組的員工與超級管理員可以改全部的圖片()
		{
			foreach (var role in new[] { await _data.RoleAsync("SYS"), RoleNames.SuperAdmin })
				foreach (var folder in new[] { "SUP/Logo", "SYS/System", null })
					Assert.Equal(NewText, await EditAsync(folder, role));
		}

		[Fact]
		public async Task 只能選自己模組資料夾裡的圖片()
		{
			var role = await _data.RoleAsync("MKT");

			AssertAllowed(await PickAsync("MKT", role));
			AssertRefused(await PickAsync("SUP", role));
			AssertRefused(await PickAsync(null, role));
		}

		[Fact]
		public async Task 只能上傳到自己模組的資料夾()
		{
			var role = await _data.RoleAsync("MKT");

			AssertRefused(await UploadAsync("SUP", "Logo", role));
			Assert.Empty(_uploads.Folders);

			AssertAllowed(await UploadAsync("MKT", "Ad", role));
			Assert.Equal(["MKT/Ad"], _uploads.Folders);
		}

		[Fact]
		public async Task 已經不在的圖片回報找不到()
		{
			var role = await _data.RoleAsync("PROD");
			var image = await ImageAsync("SUP/Logo", isDeleted: true);

			Assert.IsType<NotFoundResult>(await AsAsync(role, images => images.Form(image, default)));
		}

		/// <summary>打開圖片資訊把替代文字改掉再存檔，回傳最後存著的文字。打不開時確認直接送出也存不進去</summary>
		private async Task<string> EditAsync(string? folder, string role)
		{
			var id = await ImageAsync(folder);
			var opened = await AsAsync(role, images => images.Form(id, default));
			var version = (await AsAsync(RoleNames.SuperAdmin, async images => ((PartialViewResult)await images.Form(id, default)).Model) as AssetFormDto)!.Version;
			var saved = await AsAsync(role, images => images.Save(new AssetEditDto { FileId = id, Version = version, AltText = NewText, IsActive = true }, default));

			if (opened is PartialViewResult) AssertAllowed(saved);
			else
			{
				AssertRefused(opened);
				AssertRefused(saved);
			}
			await using var scope = database.NewScope();
			return await scope.Db.SysAssetFiles.Where(f => f.FileId == id).Select(f => f.AltText).SingleAsync();
		}

		private Task<IActionResult> PickAsync(string? module, string role)
			=> AsAsync(role, images => images.Pick(new AssetPickQuery { ModuleId = module, ProgId = "Logo" }, default));

		private Task<IActionResult> UploadAsync(string module, string prog, string role)
		{
			byte[] png = [0x89, .. "PNG\r\n\u001A\n"u8, 0, 0, 0, 0];
			var file = new FormFile(new MemoryStream(png), 0, png.Length, "File", "test.png");
			return AsAsync(role, images => images.Upload(new AssetFileUploadDto { ModuleId = module, ProgId = prog, Meta = [new() { File = file }] }, default));
		}

		private static void AssertAllowed(IActionResult result) => Assert.Null(Assert.IsType<JsonResult>(result).StatusCode);

		private static void AssertRefused(IActionResult result) => Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<JsonResult>(result).StatusCode);

		private async Task<T> AsAsync<T>(string role, Func<ImagesController, Task<T>> work)
		{
			await using var scope = database.NewScope();
			return await work(new ImagesController(new SysAssetFileService(scope.Db, _uploads), scope.Get<ModuleAccessService>())
			{
				ControllerContext = new() { HttpContext = new DefaultHttpContext { User = TestData.StaffWith(role) } }
			});
		}

		/// <summary>在這個路徑的資料夾放一張圖片，回傳編號；沒有給路徑時不放在資料夾裡</summary>
		private async Task<int> ImageAsync(string? folder, bool isDeleted = false)
		{
			await using var scope = database.NewScope();
			int? folderId = null;
			foreach (var name in folder?.Split('/') ?? [])
			{
				var current = await scope.Db.SysFolders.FirstOrDefaultAsync(f => f.ParentId == folderId && f.FolderName == name);
				if (current == null)
				{
					current = new SysFolder { FolderName = name, ParentId = folderId, IsActive = true };
					scope.Db.SysFolders.Add(current);
					await scope.Db.SaveChangesAsync();
				}
				folderId = current.FolderId;
			}
			var image = new SysAssetFile
			{
				FileKey = Guid.NewGuid().ToString("N"),
				FileUrl = "/test.png",
				FileExt = "png",
				MimeType = "image/png",
				AltText = OldText,
				CreatedDate = TaiwanTime.Now,
				IsActive = true,
				IsDeleted = isDeleted,
				FolderId = folderId
			};
			scope.Db.SysAssetFiles.Add(image);
			await scope.Db.SaveChangesAsync();
			return image.FileId;
		}

		/// <summary>代替真的上傳，只記下要放在哪個資料夾</summary>
		private sealed class FakeUploads : ISysAssetFileRepository
		{
			public List<string> Folders { get; } = [];

			public Task<AssetUploadResult> AddFilesAsync(AssetFileUploadDto upload, CancellationToken ct = default)
			{
				Folders.Add($"{upload.ModuleId}/{upload.ProgId}");
				return Task.FromResult(new AssetUploadResult([new UploadedAsset(1, "/test.png")], []));
			}

			public Task DeleteImage(int fileId, CancellationToken ct = default) => throw new NotSupportedException();
		}
	}
}
