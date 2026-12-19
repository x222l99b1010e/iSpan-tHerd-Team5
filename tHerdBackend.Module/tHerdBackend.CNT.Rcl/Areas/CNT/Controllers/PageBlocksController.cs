using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels;
using tHerdBackend.CNT.Rcl.Helpers;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.CNT;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	[Area("CNT")]
	public class PageBlocksController : Controller
	{
		private const string DeletedStatus = "9";
		private const int MaxBlocksPerPage = 200;
		private const int MaxOrderSeq = 9999;
		private const int MaxReorderItems = 500;

		private readonly tHerdDBContext _db;
		private readonly ISysAssetFileService _files; // 圖片區塊上傳到雲端（見 CntAssetUpload）
		private readonly ILogger<PageBlocksController> _logger;

		public PageBlocksController(tHerdDBContext db, ISysAssetFileService files, ILogger<PageBlocksController> logger)
		{
			_db = db;
			_files = files;
			_logger = logger;
		}

		// 文章存在且沒有在回收桶（Status=9 才是後台的軟刪除，IsDeleted 欄位沒人設）
		private bool PageIsActive(int pageId)
			=> _db.CntPages.Any(p => p.PageId == pageId && p.Status != DeletedStatus && !p.IsDeleted);

		/// <summary>
		/// 圖片區塊：檢查後上傳到雲端並回傳網址；沒選檔案回傳 null（沿用原本內容）。
		/// 格式、大小、內容不對或上傳失敗會寫進 ModelState。
		/// </summary>
		private async Task<string?> UploadBlockImageAsync(IFormFile? imageFile)
		{
			if (imageFile == null || imageFile.Length == 0) return null;

			var error = await CntAssetUpload.CheckAsync(imageFile, CntAssetUpload.ImageExtensions,
				"圖片格式只接受 jpg、png、gif、webp", HttpContext.RequestAborted);
			if (error != null)
			{
				ModelState.AddModelError("imageFile", error);
				return null;
			}

			string? url;
			try
			{
				url = await CntAssetUpload.UploadAsync(_files, imageFile, "PageBlocks", HttpContext.RequestAborted);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				_logger.LogError(ex, "CNT 區塊圖片上傳失敗");
				url = null;
			}

			if (url == null) ModelState.AddModelError("imageFile", "圖片上傳到雲端失敗，請稍後再試");
			return url;
		}

		/// <summary>
		/// 依區塊類型檢查並整理要存進資料庫的內容：文字過白名單、影片與 CTA 連結只收 http、https 與站內路徑。
		/// 不合法丟 <see cref="UserFacingException"/>。圖片區塊另外處理（上傳）。
		/// </summary>
		private static string BuildContent(string blockType, PageBlockEditVM model)
		{
			switch (blockType)
			{
				case "richtext":
					return CntBlockContent.SanitizeRichText(model.NewBlockContent);
				case "video":
					return CntBlockContent.CheckVideoUrl(model.VideoUrl);
				case "cta":
					return CntBlockContent.BuildCtaJson(model.CtaText, model.CtaUrl);
				default:
					throw new UserFacingException("區塊類型不正確");
			}
		}

		// 供 Partial 使用的清單
		// GET: /CNT/PageBlocks/List?pageId=123
		public IActionResult List(int pageId)
		{
			var blocks = _db.CntPageBlocks
				.Where(b => b.PageId == pageId)
				.OrderBy(b => b.OrderSeq)
				.ToList();
			ViewBag.PageId = pageId;
			return PartialView("_BlockList", blocks);
		}

		// GET: /CNT/PageBlocks/Add?pageId=123
		public IActionResult Add(int pageId)
		{
			if (!PageIsActive(pageId)) return NotFound();

			// 預設把 OrderSeq 放最後
			var maxOrder = _db.CntPageBlocks.Where(b => b.PageId == pageId).Select(b => (int?)b.OrderSeq).Max() ?? 0;
			var vm = new PageBlockEditVM
			{
				PageId = pageId,
				OrderSeq = Math.Min(maxOrder + 1, MaxOrderSeq),
				BlockType = "richtext"
			};
			return View(vm);
		}

		// POST: /CNT/PageBlocks/Add
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Add(PageBlockEditVM model, IFormFile? imageFile)
		{
			if (!PageIsActive(model.PageId))
			{
				ModelState.AddModelError("", "找不到對應文章，或文章已在回收桶");
				return View(model);
			}

			// 驗證 BlockType
			var blockType = CntBlockContent.NormalizeBlockType(model.BlockType);
			if (blockType == null)
				ModelState.AddModelError(nameof(model.BlockType), "BlockType 必須是 richtext / image / video / cta");
			else
				model.BlockType = blockType;

			if (model.OrderSeq > MaxOrderSeq)
				ModelState.AddModelError(nameof(model.OrderSeq), $"排序最大 {MaxOrderSeq}");

			if (_db.CntPageBlocks.Count(b => b.PageId == model.PageId) >= MaxBlocksPerPage)
				ModelState.AddModelError("", $"一篇文章最多 {MaxBlocksPerPage} 個區塊");

			if (!ModelState.IsValid) return View(model);

			string? content;
			try
			{
				if (blockType == "image")
				{
					if (imageFile == null || imageFile.Length == 0)
					{
						ModelState.AddModelError("imageFile", "請選擇圖片");
						return View(model);
					}
					content = await UploadBlockImageAsync(imageFile);
					if (!ModelState.IsValid || content == null) return View(model);
				}
				else
				{
					content = BuildContent(blockType!, model);
				}
			}
			catch (UserFacingException ex)
			{
				ModelState.AddModelError("", ex.Message);
				return View(model);
			}

			// 若未填排序 → 自動最後一個
			if (model.OrderSeq <= 0)
			{
				var maxOrder = _db.CntPageBlocks
					.Where(b => b.PageId == model.PageId)
					.Select(b => (int?)b.OrderSeq)
					.Max() ?? 0;

				model.OrderSeq = Math.Min(maxOrder + 1, MaxOrderSeq);
			}

			// 轉換成 Entity
			var block = new CntPageBlock
			{
				PageId = model.PageId,
				BlockType = blockType!,
				Content = content,
				OrderSeq = model.OrderSeq,
				CreatedDate = DateTime.Now
			};

			_db.CntPageBlocks.Add(block);
			await _db.SaveChangesAsync();

			return RedirectToAction("Edit", "Pages", new { area = "CNT", id = model.PageId });
		}

		// GET: /CNT/PageBlocks/Edit/1001
		public IActionResult Edit(int id)
		{
			var block = _db.CntPageBlocks.FirstOrDefault(b => b.PageBlockId == id);
			if (block == null) return NotFound();

			var vm = new PageBlockEditVM
			{
				PageBlockId = block.PageBlockId,
				PageId = block.PageId,
				BlockType = block.BlockType,
				Content = block.Content,
				OrderSeq = block.OrderSeq,
				NewBlockContent = block.BlockType == "richtext" ? block.Content : string.Empty,
				VideoUrl = block.BlockType == "video" ? block.Content : null
			};

			// 如果是 CTA，解析 JSON（只取文字與合法連結）
			if (block.BlockType == "cta" && !string.IsNullOrWhiteSpace(block.Content))
			{
				var (text, url) = CntBlockView.Cta(block.Content);
				vm.CtaText = text;
				vm.CtaUrl = url == "#" ? null : url;
			}

			return View(vm);
		}

		// POST: /CNT/PageBlocks/Edit/1001
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Edit(PageBlockEditVM model, IFormFile? imageFile)
		{
			var block = _db.CntPageBlocks.FirstOrDefault(b => b.PageBlockId == model.PageBlockId);
			if (block == null) return NotFound();

			// 區塊所屬文章以資料庫為準（表單的 PageId 不採用）
			model.PageId = block.PageId;

			var blockType = CntBlockContent.NormalizeBlockType(model.BlockType);
			if (blockType == null)
				ModelState.AddModelError(nameof(model.BlockType), "BlockType 必須是 richtext / image / video / cta");
			else
				model.BlockType = blockType;

			if (model.OrderSeq > MaxOrderSeq)
				ModelState.AddModelError(nameof(model.OrderSeq), $"排序最大 {MaxOrderSeq}");

			// 表單有錯就先回編輯頁，不先把圖片傳上雲端；帶回目前內容，讓「目前圖片」預覽還在
			model.Content = block.Content;
			if (!ModelState.IsValid) return View(model);

			string? content;
			try
			{
				if (blockType == "image")
				{
					var uploaded = await UploadBlockImageAsync(imageFile);
					if (!ModelState.IsValid) return View(model);

					if (uploaded != null)
					{
						content = uploaded;
					}
					else if (block.BlockType == "image" && CntBlockView.SafeUrl(block.Content).Length > 0)
					{
						content = block.Content; // 沒選新圖：沿用原本的圖片
					}
					else
					{
						// 從別的類型改成圖片，或原本沒有圖片，一定要選一張
						ModelState.AddModelError("imageFile", "請選擇圖片");
						return View(model);
					}
				}
				else
				{
					content = BuildContent(blockType!, model);
				}
			}
			catch (UserFacingException ex)
			{
				ModelState.AddModelError("", ex.Message);
				return View(model);
			}

			block.BlockType = blockType!;
			block.Content = content;
			block.OrderSeq = model.OrderSeq <= 0 ? block.OrderSeq : model.OrderSeq;
			block.RevisedDate = DateTime.Now;

			await _db.SaveChangesAsync();

			return RedirectToAction("Edit", "Pages", new { area = "CNT", id = block.PageId });
		}

		// GET: /CNT/PageBlocks/Detail/1001
		public IActionResult Details(int id)
		{
			var page = _db.CntPages
						.Include(p => p.CntPageBlocks)
						.FirstOrDefault(p => p.PageId == id);

			if (page == null) return NotFound();

			// ⚡ 在後端排序，避免 View 去跑 LINQ
			page.CntPageBlocks = page.CntPageBlocks
				.OrderBy(b => b.OrderSeq)
				.ToList();

			return View(page);

		}

		// GET: /CNT/PageBlocks/Delete/1001
		public IActionResult Delete(int id)
		{
			var block = _db.CntPageBlocks.Include(b => b.Page).FirstOrDefault(b => b.PageBlockId == id);
			if (block == null) return NotFound();
			return View(block);
		}

		// POST: /CNT/PageBlocks/Delete/1001
		[HttpPost, ActionName("Delete")]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> DeleteConfirmed(int id)
		{
			var block = _db.CntPageBlocks.FirstOrDefault(b => b.PageBlockId == id);
			if (block == null) return NotFound();

			var pageId = block.PageId;
			_db.CntPageBlocks.Remove(block);
			await _db.SaveChangesAsync();

			// 刪除後把同頁的 OrderSeq 重新壓緊（1,2,3,...）
			var blocks = _db.CntPageBlocks.Where(b => b.PageId == pageId).OrderBy(b => b.OrderSeq).ToList();
			for (int i = 0; i < blocks.Count; i++)
			{
				blocks[i].OrderSeq = i + 1;
			}
			await _db.SaveChangesAsync();

			return RedirectToAction("Edit", "Pages", new { area = "CNT", id = pageId });
		}

		// POST: /CNT/PageBlocks/Reorder
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Reorder([FromBody] List<BlockOrderVM> order)
		{
			if (order == null || !order.Any())
				return BadRequest(new { message = "沒有收到排序資料" });
			if (order.Count > MaxReorderItems)
				return BadRequest(new { message = $"一次最多調整 {MaxReorderItems} 個區塊" });
			if (order.Any(o => o.OrderSeq < 1 || o.OrderSeq > MaxOrderSeq))
				return BadRequest(new { message = $"排序必須介於 1 到 {MaxOrderSeq}" });

			// 1. 把所有涉及的區塊取出來（編號不能重複）
			var ids = order.Select(o => o.Id).Distinct().ToList();
			if (ids.Count != order.Count)
				return BadRequest(new { message = "排序資料有重複的區塊" });

			var blocks = await _db.CntPageBlocks
								  .Where(b => ids.Contains(b.PageBlockId))
								  .ToListAsync();

			// 2. 每個區塊都要存在，而且必須屬於同一篇文章（不能一次動到別篇的區塊）
			if (blocks.Count != ids.Count)
				return BadRequest(new { message = "有區塊不存在" });
			if (blocks.Select(b => b.PageId).Distinct().Count() != 1)
				return BadRequest(new { message = "排序的區塊必須屬於同一篇文章" });

			// 3. 套用新順序
			var byId = blocks.ToDictionary(b => b.PageBlockId);
			foreach (var item in order)
			{
				var block = byId[item.Id];
				block.OrderSeq = item.OrderSeq;
				block.RevisedDate = DateTime.Now;
			}

			// 4. 儲存變更（非同步）
			await _db.SaveChangesAsync();

			return Json(new { success = true, message = "排序已更新" });
		}
	}

	// DTO (用來接收前端傳來的 JSON)
	public class BlockOrderVM
	{
		public int Id { get; set; }
		public int OrderSeq { get; set; }
	}
}
