using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.SUP;

namespace tHerdBackend.Services.Common.SYS
{
	public class SysAssetFileService : ISysAssetFileService
	{
		private const string FileNotFound = "找不到這個檔案，可能已經被刪除，請重新整理";
		private const string FolderNotFound = "找不到這個資料夾，可能已經被刪除，請重新整理";

		private readonly tHerdDBContext _db;
		private readonly ISysAssetFileRepository _uploads;

		public SysAssetFileService(tHerdDBContext db, ISysAssetFileRepository uploads)
		{
			_db = db;
			_uploads = uploads;
		}

		private IQueryable<SysAssetFile> Files => _db.SysAssetFiles.Where(f => !f.IsDeleted);

		/// <summary>回收桶：刪掉後可以還原的檔案。會員大頭貼是個人資料，不列也不能還原；沒有網址的還原了也沒有圖</summary>
		private IQueryable<SysAssetFile> Trash(List<AssetFolderDto> folders)
		{
			var avatars = AvatarFolderId(folders);
			return _db.SysAssetFiles.Where(f => f.IsDeleted && !string.IsNullOrEmpty(f.FileUrl) && (f.FolderId == null || f.FolderId != avatars));
		}

		private const string AvatarsOnly = "大頭貼資料夾只放會員自己上傳的照片";

		private static int? AvatarFolderId(List<AssetFolderDto> folders)
			=> folders.FirstOrDefault(f => f.Path.Equals(AssetFolders.Avatar, StringComparison.OrdinalIgnoreCase))?.FolderId;

		// ---------- 檔案 ----------

		public async Task<(int Total, int Filtered, List<AssetRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(AssetFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var folders = await GetFoldersAsync(ct);
			var inTrash = filter.Tab == AssetFilter.Trash;
			var total = await (inTrash ? Trash(folders) : Files).CountAsync(ct);

			IQueryable<SysAssetFile> Matching(IQueryable<SysAssetFile> files)
			{
				if (filter.FolderId != null)
				{
					var within = WithDescendants(folders, filter.FolderId.Value).Select(f => f.FolderId).ToList();
					files = files.Where(f => f.FolderId != null && within.Contains(f.FolderId.Value));
				}
				return Search(files.AsNoTracking(), filter.Keyword);
			}

			var files = Matching(Files);
			var trash = Matching(Trash(folders));
			var all = await files.CountAsync(ct);
			var active = await files.CountAsync(f => f.IsActive, ct);
			var counts = new Dictionary<string, int>
			{
				[AssetFilter.All] = all, [AssetFilter.Active] = active, [AssetFilter.Inactive] = all - active, [AssetFilter.Trash] = await trash.CountAsync(ct)
			};
			var current = counts.ContainsKey(filter.Tab ?? "") ? filter.Tab! : AssetFilter.All;
			if (inTrash) files = trash;
			else if (current != AssetFilter.All) files = files.Where(f => f.IsActive == (current == AssetFilter.Active));

			var sorted = list.SortBy switch
			{
				"name" => files.Sort(f => f.AltText, list.Descending),
				"createdDate" => files.Sort(f => f.CreatedDate, list.Descending),
				_ when inTrash => files.Sort(f => f.RevisedDate, true),
				_ => files.Sort(f => f.FileId, true)
			};
			var page = await ReadPageAsync(sorted.ThenByDescending(f => f.FileId), list.Start, list.Length, ct);
			var usages = await GetUsagesAsync(page, ct);
			var paths = folders.ToDictionary(f => f.FolderId, f => f.Path);
			var rows = page.Select(f => new AssetRowDto
			{
				FileId = f.FileId,
				Name = NameOf(f),
				FileUrl = f.FileUrl,
				MimeType = f.MimeType,
				Caption = f.Caption,
				Size = SizeText(f.FileSizeBytes),
				Folder = paths.GetValueOrDefault(f.FolderId ?? 0, ""),
				CreatedDate = f.CreatedDate,
				RevisedDate = f.RevisedDate,
				IsActive = f.IsActive,
				IsDeleted = f.IsDeleted,
				Usages = usages[f.FileId]
			}).ToList();
			return (total, counts[current], rows, counts);
		}

		private static IQueryable<SysAssetFile> Search(IQueryable<SysAssetFile> files, string? keyword)
		{
			keyword = keyword?.Trim();
			return string.IsNullOrEmpty(keyword)
				? files
				: files.Where(f => f.AltText.Contains(keyword) || f.Caption.Contains(keyword) || f.FileKey.Contains(keyword));
		}

		// 先排序取出這一頁的編號再讀內容：文字欄位宣告得很寬，帶著整列排序會先等一大塊記憶體（實測 6,889 筆要 25 秒）
		private async Task<List<SysAssetFile>> ReadPageAsync(IQueryable<SysAssetFile> sorted, int skip, int take, CancellationToken ct)
		{
			var ids = await sorted.Select(f => f.FileId).Skip(skip).Take(take).ToListAsync(ct);
			var files = await _db.SysAssetFiles.AsNoTracking().Where(f => ids.Contains(f.FileId)).ToDictionaryAsync(f => f.FileId, ct);
			return ids.Where(files.ContainsKey).Select(id => files[id]).ToList();
		}

		private static string NameOf(SysAssetFile file) => string.IsNullOrWhiteSpace(file.AltText) ? Path.GetFileName(file.FileKey) : file.AltText;

		private static string SizeText(long? bytes) => bytes switch
		{
			null or 0 => "",
			>= 1024 * 1024 => $"{bytes / 1024m / 1024m:0.0} MB",
			_ => $"{Math.Max(1, Math.Round(bytes.Value / 1024m, MidpointRounding.AwayFromZero)):0} KB"
		};

		public async Task<PagedResult<SysAssetFileDto>> GetPickPageAsync(AssetPickQuery query, CancellationToken ct = default)
		{
			var files = Search(Files.AsNoTracking().ShowableImages().Where(f => f.IsActive
				&& _db.SysFolders.Any(p => p.FolderId == f.FolderId && p.FolderName == query.ProgId && p.Parent.FolderName == query.ModuleId && p.Parent.ParentId == null)), query.Keyword);

			var page = Math.Max(1, query.Page);
			var rows = await ReadPageAsync(files.OrderByDescending(f => f.FileId), (page - 1) * AssetPickQuery.PageSize, AssetPickQuery.PageSize, ct);
			return new PagedResult<SysAssetFileDto>(rows.Select(ToDto), await files.CountAsync(ct), page, AssetPickQuery.PageSize);
		}

		public async Task<SysAssetFileDto?> GetFileById(int id, CancellationToken ct = default)
			=> await Files.AsNoTracking().FirstOrDefaultAsync(f => f.FileId == id, ct) is { } file ? ToDto(file) : null;

		private static SysAssetFileDto ToDto(SysAssetFile file) => new() { FileId = file.FileId, FileUrl = file.FileUrl, MimeType = file.MimeType, AltText = file.AltText };

		public async Task<AssetFormDto?> GetFormAsync(int id, CancellationToken ct = default)
		{
			var file = await Files.AsNoTracking().FirstOrDefaultAsync(f => f.FileId == id, ct);
			if (file == null) return null;

			var folders = await GetFoldersAsync(ct);
			return new AssetFormDto
			{
				FileId = file.FileId,
				Version = VersionOf(file),
				AltText = file.AltText,
				Caption = file.Caption,
				IsActive = file.IsActive,
				FileUrl = file.FileUrl,
				FileKey = file.FileKey,
				MimeType = file.MimeType,
				Width = file.Width,
				Height = file.Height,
				Size = SizeText(file.FileSizeBytes),
				IsExternal = file.IsExternal,
				Folder = folders.FirstOrDefault(f => f.FolderId == file.FolderId)?.Path ?? "",
				CreatedDate = file.CreatedDate,
				RevisedDate = file.RevisedDate,
				Usages = (await GetUsagesAsync([file], ct))[id]
			};
		}

		private static string VersionOf(SysAssetFile file) => ContentVersion.Of(file.AltText, file.Caption, file.IsActive);

		public async Task<string> SaveAsync(AssetEditDto form, CancellationToken ct = default)
		{
			var file = await Files.FirstOrDefaultAsync(f => f.FileId == form.FileId, ct) ?? throw new UserFacingException(FileNotFound);
			if (VersionOf(file) != form.Version) throw new UserFacingException(UserFacingException.ChangedByOthers);

			file.AltText = form.AltText?.Trim();
			file.Caption = form.Caption?.Trim();
			file.IsActive = form.IsActive;
			file.RevisedDate = TaiwanTime.Now;
			await _db.SaveChangesAsync(ct);
			return "圖片資訊已儲存";
		}

		public async Task<AssetUploadResult> UploadAsync(AssetFileUploadDto upload, CancellationToken ct = default)
		{
			var path = $"{upload.ModuleId}/{upload.ProgId}";
			if (!AssetFolders.IsInUse(path) && (await GetFoldersAsync(ct)).All(f => f.ProgId == null || f.Path != path))
				throw new UserFacingException("沒有這個資料夾，不能上傳");

			// 整批都沒問題才開始存
			if (AssetUploadRules.CheckBatch(upload.Meta.Select(m => m.File).ToList()) is { } batchError) throw new UserFacingException(batchError);
			foreach (var item in upload.Meta)
			{
				if (await AssetUploadRules.CheckFileAsync(item.File, ct) is { } error) throw new UserFacingException(error);
				item.AltText = item.AltText?.Trim();
				if (string.IsNullOrEmpty(item.AltText)) item.AltText = Path.GetFileNameWithoutExtension(item.File.FileName);
				if (item.AltText.Length > AssetUploadRules.MaxAltTextLength) item.AltText = item.AltText[..AssetUploadRules.MaxAltTextLength];
				item.Caption = item.Caption?.Trim();
				if (item.Caption?.Length > AssetUploadRules.MaxCaptionLength) throw new UserFacingException($"說明最多 {AssetUploadRules.MaxCaptionLength} 字");
			}

			var result = await _uploads.AddFilesAsync(upload, ct);
			return result.Files.Count > 0 ? result : throw new UserFacingException("上傳失敗，檔案沒有存進去，請稍後再試");
		}

		public async Task<string> SetActiveAsync(IReadOnlyCollection<int> ids, bool isActive, CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			var count = await Files.Where(f => ids.Contains(f.FileId))
				.ExecuteUpdateAsync(set => set.SetProperty(f => f.IsActive, isActive).SetProperty(f => f.RevisedDate, now), ct);
			if (count == 0) throw new UserFacingException(FileNotFound);
			return $"已{(isActive ? "啟用" : "停用")} {count} 個檔案";
		}

		public async Task<string> MoveAsync(IReadOnlyCollection<int> ids, int folderId, CancellationToken ct = default)
		{
			var folders = await GetFoldersAsync(ct);
			var target = folders.FirstOrDefault(f => f.FolderId == folderId) ?? throw new UserFacingException(FolderNotFound);
			var avatars = AvatarFolderId(folders);
			if (folderId == avatars) throw new UserFacingException(AvatarsOnly);
			var files = Files.Where(f => ids.Contains(f.FileId));
			if (!await files.AnyAsync(ct)) throw new UserFacingException(FileNotFound);
			if (await files.AnyAsync(f => f.FolderId == avatars, ct)) throw new UserFacingException("會員大頭貼是個人資料，不能移到別的資料夾");

			var now = TaiwanTime.Now;
			var count = await files.Where(f => f.FolderId == null || f.FolderId != folderId)
				.ExecuteUpdateAsync(set => set.SetProperty(f => f.FolderId, folderId).SetProperty(f => f.RevisedDate, now), ct);
			if (count == 0) throw new UserFacingException($"勾選的檔案已經在「{target.Path}」");
			return $"已把 {count} 個檔案移到「{target.Path}」";
		}

		public async Task<string> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
		{
			var files = await Files.AsNoTracking().Where(f => ids.Contains(f.FileId)).OrderBy(f => f.FileId).ToListAsync(ct);
			if (files.Count == 0) throw new UserFacingException(FileNotFound);
			var usages = await GetUsagesAsync(files, ct);

			var kept = files.Where(f => usages[f.FileId].Count > 0).Select(f => $"「{NameOf(f)}」用在：{string.Join('、', usages[f.FileId])}").ToList();
			var reason = kept.Count == 0 ? "" : $"{string.Join('\n', kept)}\n正在使用的不能刪除，請先到使用的地方換掉圖片";
			var removable = files.Where(f => usages[f.FileId].Count == 0).Select(f => f.FileId).ToList();
			if (removable.Count == 0) throw new UserFacingException(reason);

			var now = TaiwanTime.Now;
			var count = await Files.Where(f => removable.Contains(f.FileId))
				.ExecuteUpdateAsync(set => set.SetProperty(f => f.IsDeleted, true).SetProperty(f => f.IsActive, false).SetProperty(f => f.RevisedDate, now), ct);
			return $"已刪除 {count} 個檔案" + (reason.Length == 0 ? "" : "\n" + reason);
		}

		public async Task<string> RestoreAsync(IReadOnlyCollection<int> ids, int? folderId, CancellationToken ct = default)
		{
			var folders = await GetFoldersAsync(ct);
			var files = Trash(folders).Where(f => ids.Contains(f.FileId));
			var from = await files.Select(f => f.FolderId).ToListAsync(ct);
			if (from.Count == 0) throw new UserFacingException("這些檔案已經不在回收桶，請重新整理");

			// 沒有資料夾的檔案其他頁面選不到
			if (folderId != null && folderId == AvatarFolderId(folders)) throw new UserFacingException(AvatarsOnly);
			var existing = folders.Select(f => f.FolderId).ToList();
			if (from.Any(f => f == null || !existing.Contains(f.Value)) && (folderId == null || !existing.Contains(folderId.Value)))
				throw new UserFacingException("原本的資料夾已經刪除，請選擇要還原到哪個資料夾");

			var now = TaiwanTime.Now;
			var count = await files.ExecuteUpdateAsync(set => set.SetProperty(f => f.IsDeleted, false).SetProperty(f => f.IsActive, true).SetProperty(f => f.RevisedDate, now)
				.SetProperty(f => f.FolderId, f => f.FolderId != null && existing.Contains(f.FolderId.Value) ? f.FolderId : folderId), ct);
			return $"已還原 {count} 個檔案";
		}

		/// <summary>檔案用在哪裡，例如「商品 2」</summary>
		private async Task<Dictionary<int, List<string>>> GetUsagesAsync(List<SysAssetFile> files, CancellationToken ct)
		{
			var ids = files.Select(f => f.FileId).ToList();
			var links = await _db.SysAssetFiles.AsNoTracking().Where(f => ids.Contains(f.FileId))
				.Select(f => new
				{
					f.FileId,
					Products = f.ProdProductImages.Count,
					Reviews = f.ProdProductReviewImages.Count,
					Logos = _db.SupBrands.Count(b => b.LogoImgId == f.FileId),
					Banners = f.SupBrands.Count,
					SideImages = _db.SupBrands.Count(b => b.SideImgId == f.FileId),
					BrandContents = f.SupBrandArticles.Count + f.SupBrandAccordionContents.Count,
					Ads = f.MktAds.Count,
					Campaigns = f.MktCampaigns.Count,
					Articles = f.CntPageBlocks.Count + f.CntMedia.Count,
					Tickets = f.CsTickets.Count,
					Returns = f.OrdReturnRequests.Count,
					Seo = f.SysSeoMetaAssets.Count,
					Avatars = _db.AspNetUsers.Count(u => u.ImgId == f.FileId)
				})
				.ToDictionaryAsync(f => f.FileId, ct);

			var articles = await ReadTextImagesAsync(_db.CntPageBlocks.Select(b => new ContentText { ImgId = b.ImgId, Html = b.Content }), ct);
			var brandContents = await ReadTextImagesAsync(_db.SupBrandArticles.Select(c => new ContentText { ImgId = c.ImgId, Html = c.Content })
				.Concat(_db.SupBrandAccordionContents.Select(c => new ContentText { ImgId = c.ImgId, Html = c.Content })), ct);
			var faqs = await ReadTextImagesAsync(_db.CsFaqs.Select(f => new ContentText { Html = f.AnswerHtml }), ct);
			// 啟用中的版面，橫幅記在品牌上；沒啟用的只寫在版面內容裡
			var otherBanners = (await _db.SupBrandLayoutConfigs.Where(l => !l.IsActive).Select(l => l.LayoutJson).ToListAsync(ct))
				.SelectMany(BrandLayoutService.BannerIdsIn).ToLookup(id => id);

			return files.ToDictionary(f => f.FileId, f =>
			{
				var link = links[f.FileId];
				int InTexts(List<(int? ImgId, HashSet<string> Urls)> texts) => texts.Count(t => t.ImgId != f.FileId && t.Urls.Contains(f.FileUrl));
				return new List<(string Text, int Count)>
				{
					("商品", link.Products), ("商品評價", link.Reviews), ("品牌 Logo", link.Logos), ("品牌橫幅", link.Banners),
					("品牌重點說明旁的圖片", link.SideImages), ("品牌內容", link.BrandContents + InTexts(brandContents)), ("沒啟用的品牌版面", otherBanners[f.FileId].Count()),
					("廣告", link.Ads), ("活動", link.Campaigns), ("文章", link.Articles + InTexts(articles)), ("常見問題", InTexts(faqs)), ("客服工單", link.Tickets),
					("退貨申請", link.Returns), ("SEO", link.Seo), ("會員頭像", link.Avatars)
				}.Where(u => u.Count > 0).Select(u => $"{u.Text} {u.Count}").ToList();
			});
		}

		/// <summary>一筆內容的文字；ImgId 是它另外選的圖片，已經用編號算過</summary>
		private sealed class ContentText
		{
			public int? ImgId { get; init; }
			public string? Html { get; init; }
		}

		/// <summary>有放圖片的文字，各自用到哪些圖片網址</summary>
		private static async Task<List<(int? ImgId, HashSet<string> Urls)>> ReadTextImagesAsync(IQueryable<ContentText> texts, CancellationToken ct)
			=> (await texts.Where(t => t.Html!.Contains("<img")).ToListAsync(ct))
				.ConvertAll(t => (t.ImgId, AssetImages.UrlsIn(HtmlWhitelist.SanitizeRichForDisplay(t.Html)).ToHashSet(StringComparer.OrdinalIgnoreCase)));

		// ---------- 資料夾 ----------

		public async Task<List<AssetFolderDto>> GetFoldersAsync(CancellationToken ct = default)
		{
			var folders = await _db.SysFolders.AsNoTracking().OrderBy(f => f.FolderName).ToListAsync(ct);
			var counts = await Files.Where(f => f.FolderId != null).GroupBy(f => f.FolderId!.Value)
				.Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
			var children = folders.ToLookup(f => f.ParentId);
			var tree = new List<AssetFolderDto>();

			AssetFolderDto Add(SysFolder folder, AssetFolderDto? parent)
			{
				var path = parent == null ? folder.FolderName : $"{parent.Path}/{folder.FolderName}";
				var canUpload = parent is { Depth: 0 } && AssetUploadRules.IsValidSegment(parent.FolderName) && AssetUploadRules.IsValidSegment(folder.FolderName);
				var node = new AssetFolderDto
				{
					FolderId = folder.FolderId,
					ParentId = folder.ParentId,
					FolderName = folder.FolderName,
					Path = path,
					Depth = parent == null ? 0 : parent.Depth + 1,
					IsLocked = AssetFolders.IsInUse(path),
					ModuleId = canUpload ? parent!.FolderName : null,
					ProgId = canUpload ? folder.FolderName : null
				};
				tree.Add(node);
				node.Files = counts.GetValueOrDefault(folder.FolderId) + children[folder.FolderId].Sum(child => Add(child, node).Files);
				return node;
			}

			foreach (var root in children[null]) Add(root, null);
			return tree;
		}

		private static IEnumerable<AssetFolderDto> WithDescendants(List<AssetFolderDto> folders, int id)
		{
			var folder = folders.FirstOrDefault(f => f.FolderId == id);
			return folder == null ? [] : folders.Where(f => f == folder || f.Path.StartsWith(folder.Path + "/"));
		}

		public async Task<FolderFormDto?> GetFolderFormAsync(int? id, int? parentId, CancellationToken ct = default)
		{
			var folders = await GetFoldersAsync(ct);
			if (id == null) return new FolderFormDto { ParentId = parentId, Parents = folders };

			var folder = folders.FirstOrDefault(f => f.FolderId == id);
			return folder == null ? null : new FolderFormDto
			{
				FolderId = folder.FolderId,
				FolderName = folder.FolderName,
				ParentId = folder.ParentId,
				Parents = folders.Except(WithDescendants(folders, folder.FolderId)).ToList()
			};
		}

		public async Task<(string Message, List<FieldError> Errors)> SaveFolderAsync(FolderEditDto form, CancellationToken ct = default)
		{
			var folders = await GetFoldersAsync(ct);
			var name = form.FolderName.Trim();
			if (form.ParentId != null && folders.All(f => f.FolderId != form.ParentId)) throw new UserFacingException(FolderNotFound);

			SysFolder? folder = null;
			if (form.FolderId != 0)
			{
				folder = await _db.SysFolders.FirstOrDefaultAsync(f => f.FolderId == form.FolderId, ct) ?? throw new UserFacingException(FolderNotFound);
				CheckNotLocked(folders, form.FolderId);
				if (WithDescendants(folders, form.FolderId).Any(f => f.FolderId == form.ParentId))
					return ("", [new(nameof(form.ParentId), "不能放到自己底下")]);
			}

			var duplicate = new List<FieldError> { new(nameof(form.FolderName), "同一個地方已經有同名的資料夾") };
			if (await _db.SysFolders.AnyAsync(f => f.ParentId == form.ParentId && f.FolderName == name && f.FolderId != form.FolderId, ct)) return ("", duplicate);

			if (folder == null)
			{
				folder = new SysFolder { IsActive = true };
				_db.SysFolders.Add(folder);
			}
			folder.FolderName = name;
			folder.ParentId = form.ParentId;
			try
			{
				await _db.SaveChangesAsync(ct);
			}
			catch (Exception ex) when (SqlErrors.IsDuplicate(ex))
			{
				return ("", duplicate);
			}
			return ($"資料夾「{name}」已儲存", []);
		}

		private static void CheckNotLocked(List<AssetFolderDto> folders, int id)
		{
			if (folders.Any(f => f.FolderId == id && f.IsLocked))
				throw new UserFacingException("這個資料夾是其他頁面選圖固定使用的，不能改名、搬移或刪除");
		}

		public async Task<string> DeleteFolderAsync(int id, CancellationToken ct = default)
		{
			var folders = await GetFoldersAsync(ct);
			var folder = folders.FirstOrDefault(f => f.FolderId == id) ?? throw new UserFacingException(FolderNotFound);
			CheckNotLocked(folders, id);
			if (folder.Files > 0 || WithDescendants(folders, id).Count() > 1)
				throw new UserFacingException($"「{folder.FolderName}」裡面還有檔案或資料夾，請先移走或刪除");

			return await _db.InTransactionAsync(async () =>
			{
				// 已刪除的檔案還留著紀錄，資料夾沒了就不再屬於任何資料夾
				await _db.SysAssetFiles.Where(f => f.FolderId == id && f.IsDeleted).ExecuteUpdateAsync(set => set.SetProperty(f => f.FolderId, (int?)null), ct);
				await _db.SysFolders.Where(f => f.FolderId == id).ExecuteDeleteAsync(ct);
				return $"已刪除資料夾「{folder.FolderName}」";
			}, ct);
		}
	}
}
