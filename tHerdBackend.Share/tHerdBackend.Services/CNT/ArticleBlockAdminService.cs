using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.Common.SYS;

namespace tHerdBackend.Services.CNT
{
	public class ArticleBlockAdminService : IArticleBlockAdminService
	{
		private const int MaxBlocks = 200;
		private const string BlockNotFound = "找不到這個內容區塊，可能已經被刪除，請重新整理";

		private readonly tHerdDBContext _db;
		private readonly string? _frontUrl;

		public ArticleBlockAdminService(tHerdDBContext db, IConfiguration config, IHostEnvironment env)
		{
			_db = db;
			_frontUrl = FrontSite.BaseUrl(config, env);
		}

		#region 查詢

		public async Task<List<ArticleBlockDto>> GetListAsync(int pageId, CancellationToken ct = default)
		{
			var blocks = await _db.CntPageBlocks.AsNoTracking()
				.Where(b => b.PageId == pageId)
				.OrderBy(b => b.OrderSeq).ThenBy(b => b.PageBlockId)
				.Select(b => new { b.PageBlockId, b.BlockType, b.Content, b.Img.AltText, IsHidden = b.Img != null && (!b.Img.IsActive || b.Img.IsDeleted) })
				.ToListAsync(ct);
			var list = blocks.ConvertAll(b =>
			{
				var type = b.BlockType.Trim().ToLowerInvariant();
				var content = CntBlockContent.ToSafeContent(type, b.Content);
				var block = new ArticleBlockDto { PageBlockId = b.PageBlockId, BlockType = type, HasHiddenImage = type == BlockCodes.Image && b.IsHidden };
				if (type == BlockCodes.RichText) block.Html = content;
				if (type == BlockCodes.Image) (block.ImageUrl, block.ImageAlt) = (content, b.AltText);
				if (type == BlockCodes.Link)
				{
					(block.LinkText, block.LinkUrl) = ReadLink(content);
					// 站內路徑在後台直接點會連到後台自己的網址
					block.LinkHref = block.LinkUrl?.StartsWith('/') != true ? block.LinkUrl : _frontUrl == null ? null : _frontUrl + block.LinkUrl;
				}
				return block;
			});

			var texts = list.Where(b => b.BlockType == BlockCodes.RichText).ToList();
			var hidden = await _db.SysAssetFiles.HiddenInAsync(texts.Select(b => b.Html ?? ""), ct);
			foreach (var text in texts) text.HasHiddenImage = AssetImages.UrlsIn(text.Html ?? "").Any(hidden.Contains);
			return list;
		}

		public async Task<ArticleBlockFormDto?> GetFormAsync(int id, int pageId, string? blockType, CancellationToken ct = default)
		{
			if (id == 0)
			{
				var type = blockType is BlockCodes.Image or BlockCodes.Link ? blockType : BlockCodes.RichText;
				var exists = await _db.Articles().AnyAsync(p => p.PageId == pageId && p.Status != ArticleCodes.Trashed, ct);
				return exists ? new ArticleBlockFormDto { PageId = pageId, BlockType = type } : null;
			}

			var block = await _db.CntPageBlocks.AsNoTracking().FirstOrDefaultAsync(b => b.PageBlockId == id && b.Page.Status != ArticleCodes.Trashed, ct);
			if (block == null) return null;
			var form = new ArticleBlockFormDto
			{
				PageBlockId = block.PageBlockId,
				PageId = block.PageId,
				Version = VersionOf(block),
				BlockType = block.BlockType,
				ImgId = block.ImgId
			};
			var content = CntBlockContent.ToSafeContent(block.BlockType, block.Content);
			if (block.BlockType == BlockCodes.RichText) form.Html = content;
			if (block.BlockType == BlockCodes.Image) form.ImageUrl = content;
			if (block.BlockType == BlockCodes.Link) (form.LinkText, form.LinkUrl) = ReadLink(content);
			return form;
		}

		private static long VersionOf(CntPageBlock block) => (block.RevisedDate ?? block.CreatedDate).Ticks;

		private static (string? Text, string? Url) ReadLink(string json)
		{
			var fields = JsonSerializer.Deserialize<Dictionary<string, string>>(json)!;
			return (fields.GetValueOrDefault("text"), fields.GetValueOrDefault("url"));
		}

		#endregion

		#region 存檔

		public Task<(string Message, List<FieldError> Errors)> SaveAsync(ArticleBlockEditDto form, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				CntPageBlock? block = null;
				if (form.PageBlockId != 0)
				{
					block = await _db.CntPageBlocks.AsNoTracking().FirstOrDefaultAsync(b => b.PageBlockId == form.PageBlockId, ct)
						?? throw new UserFacingException(BlockNotFound);
					form.PageId = block.PageId;
				}
				var page = await _db.LockArticleAsync(form.PageId, ct);
				if (block != null)
				{
					// 鎖住文章之後重讀，才是別人剛存好的版本
					block = await _db.CntPageBlocks.FirstOrDefaultAsync(b => b.PageBlockId == form.PageBlockId, ct) ?? throw new UserFacingException(BlockNotFound);
					if (VersionOf(block) != form.Version) throw new UserFacingException(UserFacingException.ChangedByOthers);
					form.BlockType = block.BlockType;
				}
				else if (await _db.CntPageBlocks.CountAsync(b => b.PageId == page.PageId, ct) >= MaxBlocks)
				{
					throw new UserFacingException($"一篇文章最多 {MaxBlocks} 個內容區塊");
				}

				var errors = new List<FieldError>();
				var content = form.BlockType switch
				{
					BlockCodes.RichText => ReadHtml(form, errors),
					BlockCodes.Image => await ReadImageAsync(form, block, errors, ct),
					BlockCodes.Link => ReadLinkFields(form, errors),
					_ => throw new UserFacingException("前台不支援這種內容區塊，不能編輯")
				};
				if (errors.Count > 0) return ("", errors);

				if (block == null)
				{
					var last = await _db.CntPageBlocks.Where(b => b.PageId == page.PageId).MaxAsync(b => (int?)b.OrderSeq, ct) ?? 0;
					block = new CntPageBlock { PageId = page.PageId, BlockType = form.BlockType, OrderSeq = last + 1, CreatedDate = TaiwanTime.Now };
					_db.CntPageBlocks.Add(block);
				}
				else
				{
					block.RevisedDate = TaiwanTime.Now;
				}
				block.Content = content;
				block.ImgId = form.BlockType == BlockCodes.Image ? form.ImgId : null;
				page.Touch();
				await _db.SaveChangesAsync(ct);
				return ($"{BlockCodes.Text(form.BlockType)}區塊已儲存" + (page.Status == ArticleCodes.Published ? "，前台已經更新" : ""), errors);
			}, ct);

		private static string? ReadHtml(ArticleBlockEditDto form, List<FieldError> errors)
		{
			if (form.Html?.Length > HtmlWhitelist.MaxLength)
			{
				errors.Add(new FieldError(nameof(form.Html), $"內容太長，請拆成兩個區塊（連同格式最多 {HtmlWhitelist.MaxLength:N0} 字）"));
				return null;
			}
			var html = HtmlWhitelist.SanitizeRich(form.Html);
			if (HtmlWhitelist.ToText(html).Length > 0 || html.Contains("<img", StringComparison.Ordinal)) return html;
			errors.Add(new FieldError(nameof(form.Html), "請填內容"));
			return null;
		}

		/// <summary>存圖片的網址（前台讀這個）與編號。舊資料只有網址，沒有換圖就照舊</summary>
		private async Task<string?> ReadImageAsync(ArticleBlockEditDto form, CntPageBlock? block, List<FieldError> errors, CancellationToken ct)
		{
			if (block != null && form.ImgId == block.ImgId && !string.IsNullOrEmpty(block.Content)) return block.Content;

			var file = await _db.SysAssetFiles.AsNoTracking().FirstOrDefaultAsync(f => f.FileId == form.ImgId && !f.IsDeleted && f.IsActive, ct);
			if (file != null && file.MimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
				&& CntBlockContent.TryNormalizeUrl(file.FileUrl, allowRelative: true, out var url)) return url;
			errors.Add(new FieldError(nameof(form.ImgId), form.ImgId == null ? "請選擇圖片" : "這個檔案不是圖片，或剛被停用、刪除，請重新選擇"));
			return null;
		}

		private static string? ReadLinkFields(ArticleBlockEditDto form, List<FieldError> errors)
		{
			var text = form.LinkText?.Trim();
			if (string.IsNullOrEmpty(text)) errors.Add(new FieldError(nameof(form.LinkText), "請填按鈕文字"));
			if (!CntBlockContent.TryNormalizeUrl(form.LinkUrl, allowRelative: true, out var url))
				errors.Add(new FieldError(nameof(form.LinkUrl), "請填 https:// 開頭的網址，或 / 開頭的站內路徑"));
			return errors.Count > 0 ? null : JsonSerializer.Serialize(new { text, url });
		}

		public Task<string> DeleteAsync(int id, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var pageId = await _db.CntPageBlocks.Where(b => b.PageBlockId == id).Select(b => (int?)b.PageId).FirstOrDefaultAsync(ct)
					?? throw new UserFacingException(BlockNotFound);
				var page = await _db.LockArticleAsync(pageId, ct);
				await _db.CntMedia.Where(m => m.PageBlockId == id).ExecuteDeleteAsync(ct);
				if (await _db.CntPageBlocks.Where(b => b.PageBlockId == id).ExecuteDeleteAsync(ct) == 0) throw new UserFacingException(BlockNotFound);
				page.Touch();
				await _db.SaveChangesAsync(ct);
				return "區塊已刪除" + (page.Status == ArticleCodes.Published && !await _db.HasContentAsync(pageId, ct)
					? "\n文章現在沒有任何內容，但仍然是發布狀態，前台會看到空白的文章" : "");
			}, ct);

		public Task ReorderAsync(int pageId, IReadOnlyList<int> ids, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var page = await _db.LockArticleAsync(pageId, ct);
				var blocks = await _db.CntPageBlocks.Where(b => b.PageId == pageId).ToDictionaryAsync(b => b.PageBlockId, ct);
				if (ids.Count != blocks.Count || ids.Distinct().Count() != ids.Count || !ids.All(blocks.ContainsKey))
					throw new UserFacingException("內容區塊剛被別人新增或刪除，順序沒有存檔，請重新整理");

				for (var i = 0; i < ids.Count; i++) blocks[ids[i]].OrderSeq = i + 1;
				page.Touch();
				await _db.SaveChangesAsync(ct);
				return true;
			}, ct);

		#endregion
	}
}
