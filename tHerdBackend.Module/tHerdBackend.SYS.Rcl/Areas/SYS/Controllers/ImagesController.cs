using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Services.USER;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.SYS.Rcl.Areas.SYS.Controllers
{
	/// <summary>
	/// 圖片/影片管理，以及各模組共用的選圖、上傳、圖片資訊（Views/Shared/_ImageTools）。
	/// 共用的 Pick、Upload、Form、Save 有任一模組權限就能用，但只限自己模組的資料夾；其他要有系統模組（ModuleAccessFilter）
	/// </summary>
	[Area("SYS")]
	public class ImagesController : Controller
	{
		private readonly ISysAssetFileService _files;
		private readonly ModuleAccessService _access;

		public ImagesController(ISysAssetFileService files, ModuleAccessService access)
		{
			_files = files;
			_access = access;
		}

		[HttpGet]
		public IActionResult Index() => View();

		// ---------- 各模組共用 ----------

		[HttpGet]
		public async Task<IActionResult> Pick(AssetPickQuery query, CancellationToken ct)
			=> await RefuseAsync($"{query.ModuleId}/{query.ProgId}") ?? Json(await _files.GetPickPageAsync(query, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		[RequestSizeLimit(AssetUploadRules.MaxRequestBytes)]
		public async Task<IActionResult> Upload(AssetFileUploadDto upload, CancellationToken ct)
		{
			var folder = $"{upload.ModuleId}/{upload.ProgId}";
			if (await RefuseAsync(folder) is { } refused) return refused;
			// 會員換大頭貼走另一條路（MemberProfileService），後台不能傳進這個資料夾
			if (folder.Equals(AssetFolders.Avatar, StringComparison.OrdinalIgnoreCase)) return AdminResults.Refused("大頭貼資料夾只放會員自己上傳的照片");

			var result = await _files.UploadAsync(upload, ct);
			var message = $"已上傳 {result.Files.Count} 個檔案" + (result.Failed.Count == 0 ? "" : $"\n沒有成功，請再試一次：{string.Join('、', result.Failed)}");
			return Json(new { success = true, message, fileIds = result.Files.Select(f => f.FileId) });
		}

		[HttpGet]
		public async Task<IActionResult> Form(int id, CancellationToken ct)
			=> await _files.GetFormAsync(id, ct) is { } form ? await RefuseAsync(form.Folder) ?? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(AssetEditDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			if (await _files.GetFormAsync(form.FileId, ct) is { } file && await RefuseAsync(file.Folder) is { } refused) return refused;

			return this.Saved(await _files.SaveAsync(form, ct));
		}

		/// <summary>
		/// 資料夾最上層的名稱就是模組。不是自己的模組時回傳拒絕的說明，可以用時是 null；
		/// 有系統模組的員工在圖片管理本來就能改全部，不受限
		/// </summary>
		private async Task<IActionResult?> RefuseAsync(string folder)
		{
			var modules = await _access.GetModulesAsync(User);
			if (modules == null || modules.Contains("SYS") || modules.Contains(folder.Split('/')[0])) return null;

			var place = folder == "" ? "這個檔案沒有放在資料夾裡" : $"您沒有「{folder}」圖片資料夾的權限";
			return AdminResults.Refused($"{place}，請找可以使用「圖片/影片管理」的同事處理");
		}

		// ---------- 檔案 ----------

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, AssetFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows, counts) = await _files.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows, counts);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SetActive(int[] ids, bool isActive, CancellationToken ct) => this.Saved(await _files.SetActiveAsync(ids, isActive, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Move(int[] ids, int folderId, CancellationToken ct) => this.Saved(await _files.MoveAsync(ids, folderId, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int[] ids, CancellationToken ct) => this.Saved(await _files.DeleteAsync(ids, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Restore(int[] ids, int? folderId, CancellationToken ct) => this.Saved(await _files.RestoreAsync(ids, folderId, ct));

		// ---------- 資料夾 ----------

		[HttpGet]
		public async Task<IActionResult> Folders(CancellationToken ct) => Json(await _files.GetFoldersAsync(ct));

		[HttpGet]
		public async Task<IActionResult> FolderForm(int? id, int? parentId, CancellationToken ct)
			=> await _files.GetFolderFormAsync(id, parentId, ct) is { } form ? PartialView("_FolderForm", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SaveFolder(FolderEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _files.SaveFolderAsync(form, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> DeleteFolder(int id, CancellationToken ct) => this.Saved(await _files.DeleteFolderAsync(id, ct));
	}
}
