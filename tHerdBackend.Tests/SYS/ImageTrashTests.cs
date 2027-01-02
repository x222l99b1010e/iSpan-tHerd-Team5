using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common.SYS;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.SYS
{
	/// <summary>圖片管理的回收桶：刪掉的檔案可以還原，會員大頭貼除外</summary>
	[Collection(DatabaseCollection.Name)]
	public class ImageTrashTests(TestDatabase database)
	{
		private const string Folder = "PROD/Products";
		private static readonly ListQuery FirstPage = new(0, 0, 100, null, null, false);

		private readonly TestData _data = new(database);

		// 清單用關鍵字只看這個測試自己的檔案
		private readonly string _key = Guid.NewGuid().ToString("N");

		[Fact]
		public async Task 刪掉的檔案在回收桶還原後可以再選用()
		{
			var (image, other) = (await ImageAsync(Folder), await ImageAsync(Folder));
			await OnFilesAsync(files => files.DeleteAsync([image.FileId]));

			var row = Assert.Single(await ListAsync(AssetFilter.Trash));
			Assert.Equal((image.FileId, Folder, true), (row.FileId, row.Folder, row.IsDeleted));
			Assert.InRange(row.RevisedDate!.Value, TaiwanTime.Now.AddMinutes(-5), TaiwanTime.Now.AddMinutes(1));
			Assert.Equal([other.FileId], (await ListAsync(AssetFilter.All)).Select(f => f.FileId));
			Assert.Equal([other.FileId], await PickAsync());

			Assert.Equal("已還原 1 個檔案", await RestoreAsync(null, image));

			Assert.Empty(await ListAsync(AssetFilter.Trash));
			Assert.Equal([other.FileId, image.FileId], await PickAsync());
		}

		[Fact]
		public async Task 分頁的筆數和清單一樣都照查詢條件算()
		{
			await ImageAsync(Folder);
			await ImageAsync(Folder, f => f.IsActive = false);
			await ImageAsync(Folder, Deleted);
			await ImageAsync("PROD/Products/Old", Deleted);
			await ImageAsync("SUP/Logo", Deleted);
			var products = (await ImageAsync(Folder, Deleted)).FolderId;

			Assert.Equal((4, "all 2,active 1,inactive 1,trash 4"), await CountAsync(null));
			Assert.Equal((3, "all 2,active 1,inactive 1,trash 3"), await CountAsync(products));

			async Task<(int, string)> CountAsync(int? folder)
			{
				var (_, filtered, rows, counts) = await OnFilesAsync(files => files.GetListAsync(new AssetFilter { Tab = AssetFilter.Trash, Keyword = _key, FolderId = folder }, FirstPage));
				Assert.Equal(filtered, rows.Count);
				return (filtered, string.Join(',', counts.Select(c => $"{c.Key} {c.Value}")));
			}
		}

		[Fact]
		public async Task 最近刪除的排在最前面()
		{
			var early = await ImageAsync(Folder, f => (f.IsDeleted, f.RevisedDate) = (true, TaiwanTime.Now));
			var late = await ImageAsync(Folder, f => (f.IsDeleted, f.RevisedDate) = (true, TaiwanTime.Now.AddDays(-1)));

			Assert.Equal([early.FileId, late.FileId], (await ListAsync(AssetFilter.Trash)).Select(f => f.FileId));
		}

		[Fact]
		public async Task 會員大頭貼與沒有網址的檔案不列也不能還原()
		{
			var avatar = await ImageAsync(AssetFolders.Avatar, Deleted);
			var empty = await ImageAsync(Folder, f => (f.IsDeleted, f.FileUrl) = (true, ""));

			Assert.Empty(await ListAsync(AssetFilter.Trash));
			await Assert.ThrowsAsync<UserFacingException>(() => RestoreAsync(null, avatar, empty));

			var image = await ImageAsync(Folder, Deleted);
			Assert.Equal("已還原 1 個檔案", await RestoreAsync(null, avatar, empty, image));
			Assert.Equal([image.FileId], (await ListAsync(AssetFilter.All)).Select(f => f.FileId));
		}

		[Fact]
		public async Task 大頭貼資料夾不能搬進搬出也不能還原進去()
		{
			var avatar = await ImageAsync(AssetFolders.Avatar);
			var image = await ImageAsync(Folder);
			var removed = await ImageAsync(Folder, Deleted);

			await Assert.ThrowsAsync<UserFacingException>(() => OnFilesAsync(files => files.MoveAsync([avatar.FileId], image.FolderId!.Value)));
			await Assert.ThrowsAsync<UserFacingException>(() => OnFilesAsync(files => files.MoveAsync([image.FileId], avatar.FolderId!.Value)));
			await Assert.ThrowsAsync<UserFacingException>(() => RestoreAsync(avatar.FolderId, removed));
		}

		[Fact]
		public async Task 原本的資料夾刪掉了要選一個才能還原()
		{
			var folder = $"PROD/{_key[..12]}";
			var moved = await ImageAsync(folder);
			var target = (await _data.ImageAsync(Folder)).FolderId;
			await OnFilesAsync(files => files.DeleteAsync([moved.FileId]));
			await OnFilesAsync(files => files.DeleteFolderAsync(moved.FolderId!.Value));
			// 以前刪資料夾時沒有清掉檔案記的資料夾編號
			var old = await ImageAsync(null, f => (f.IsDeleted, f.FolderId) = (true, int.MaxValue));
			var kept = await ImageAsync("SUP/Logo", Deleted);
			Assert.Equal(["", "", "SUP/Logo"], (await ListAsync(AssetFilter.Trash)).Select(f => f.Folder).Order());

			foreach (var missing in new int?[] { null, int.MaxValue })
				await Assert.ThrowsAsync<UserFacingException>(() => RestoreAsync(missing, moved, old, kept));
			Assert.Equal(3, (await ListAsync(AssetFilter.Trash)).Count);

			Assert.Equal("已還原 3 個檔案", await RestoreAsync(target, moved, old, kept));
			var folders = (await ListAsync(AssetFilter.Active)).ToDictionary(f => f.FileId, f => f.Folder);
			Assert.Equal((Folder, Folder, "SUP/Logo"), (folders[moved.FileId], folders[old.FileId], folders[kept.FileId]));
		}

		[Fact]
		public async Task 不在回收桶的不能還原()
		{
			var image = await ImageAsync(Folder, f => f.IsActive = false);

			await Assert.ThrowsAsync<UserFacingException>(() => RestoreAsync(null, image));

			Assert.Single(await ListAsync(AssetFilter.Inactive));
		}

		private static void Deleted(SysAssetFile file) => (file.IsDeleted, file.IsActive) = (true, false);

		private Task<SysAssetFile> ImageAsync(string? folder, Action<SysAssetFile>? change = null) => _data.ImageAsync(folder, f =>
		{
			f.Caption = _key;
			change?.Invoke(f);
		});

		private Task<List<AssetRowDto>> ListAsync(string tab)
			=> OnFilesAsync(async files => (await files.GetListAsync(new AssetFilter { Tab = tab, Keyword = _key }, FirstPage)).Rows);

		private Task<List<int>> PickAsync() => OnFilesAsync(async files
			=> (await files.GetPickPageAsync(new AssetPickQuery { ModuleId = "PROD", ProgId = "Products", Keyword = _key })).Items.Select(f => f.FileId).ToList());

		private Task<string> RestoreAsync(int? folder, params SysAssetFile[] images)
			=> OnFilesAsync(files => files.RestoreAsync([.. images.Select(f => f.FileId)], folder));

		private async Task<T> OnFilesAsync<T>(Func<SysAssetFileService, Task<T>> work)
		{
			await using var scope = database.NewScope();
			return await work(new SysAssetFileService(scope.Db, new FakeUploads()));
		}
	}
}
