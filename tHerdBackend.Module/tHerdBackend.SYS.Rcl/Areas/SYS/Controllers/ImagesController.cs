using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.SYS.Rcl.Areas.SYS.Controllers
{
	/// <summary>
	/// 圖片/影片管理，以及各模組共用的選圖、上傳、圖片資訊（Views/Shared/_ImageTools）。
	/// 共用的 Pick、Upload、Form、Save 有任一模組權限就能用，其他要有系統模組（ModuleAccessFilter）
	/// </summary>
	[Area("SYS")]
	public class ImagesController : Controller
	{
		private readonly ISysAssetFileService _files;

		public ImagesController(ISysAssetFileService files) => _files = files;

		[HttpGet]
		public IActionResult Index() => View();

		// ---------- 各模組共用 ----------

		[HttpGet]
		public async Task<IActionResult> Pick(AssetPickQuery query, CancellationToken ct) => Json(await _files.GetPickPageAsync(query, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		[RequestSizeLimit(AssetUploadRules.MaxRequestBytes)]
		public async Task<IActionResult> Upload(AssetFileUploadDto upload, CancellationToken ct)
		{
			var result = await _files.UploadAsync(upload, ct);
			var message = $"已上傳 {result.Files.Count} 個檔案" + (result.Failed.Count == 0 ? "" : $"\n沒有成功，請再試一次：{string.Join('、', result.Failed)}");
			return Json(new { success = true, message, fileIds = result.Files.Select(f => f.FileId) });
		}

		[HttpGet]
		public async Task<IActionResult> Form(int id, CancellationToken ct)
			=> await _files.GetFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(AssetEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _files.SaveAsync(form, ct)) : this.InvalidForm();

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
