using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.DTOs.SUP.BrandLayout;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.Common.SYS;

namespace tHerdBackend.Services.SUP
{
	/// <summary>
	/// LayoutJson 只記錄區塊的順序、種類與內容編號，文字放在 SUP_BrandAccordionContent、SUP_BrandArticle。
	/// 橫幅的 contentId 是圖片檔案編號；前台的橫幅圖讀的是 SUP_Brand.ImgId，所以啟用版本時一起更新。
	/// </summary>
	public class BrandLayoutService : IBrandLayoutService
	{
		private const int MaxBlocks = 50;
		private const int MaxTitleLength = 100;
		private const int MaxLinkLength = 500;
		private const string NotFound = "找不到這個版本，可能已經被刪除，請重新整理";
		private const string Changed = "這個版本剛被別人修改過。請先複製您改的內容，重新打開再修改";

		private static readonly JsonSerializerOptions JsonOptions = new()
		{
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
		};

		private readonly tHerdDBContext _db;

		public BrandLayoutService(tHerdDBContext db) => _db = db;

		/// <summary>LayoutJson 陣列裡的一項</summary>
		private record LayoutItem(string Type, int ContentId, string? LinkUrl = null)
		{
			public bool Is(string type) => string.Equals(Type, type, StringComparison.OrdinalIgnoreCase);
		}

		private static List<LayoutItem> Parse(string? json)
			=> string.IsNullOrWhiteSpace(json) ? new() : JsonSerializer.Deserialize<List<LayoutItem>>(json, JsonOptions) ?? new();

		/// <summary>版面內容裡橫幅的圖片編號</summary>
		internal static List<int> BannerIdsIn(string? layoutJson) => IdsOf(Parse(layoutJson), BrandBlockTypes.Banner);

		private static List<int> IdsOf(IEnumerable<LayoutItem> items, string type)
			=> items.Where(i => i.Is(type)).Select(i => i.ContentId).Distinct().ToList();

		#region 查詢

		public async Task<BrandPageLayoutDto> GetPublishedAsync(int brandId, CancellationToken ct = default)
		{
			var active = await _db.SupBrandLayoutConfigs.AsNoTracking()
				.Where(l => l.BrandId == brandId && l.IsActive).Select(l => l.LayoutJson).FirstOrDefaultAsync(ct);
			if (active == null)
			{
				// 舊資料存檔時沒有過濾，顯示前再過濾一次
				var legacy = (await LegacyAccordionsAsync(brandId, ct))
					.ConvertAll(c => new { c.ContentId, Title = c.ContentTitle ?? "", Text = HtmlWhitelist.Sanitize(c.Content) });
				var hiddenImages = await _db.SysAssetFiles.HiddenInAsync(legacy.Select(c => c.Text), ct);
				return new BrandPageLayoutDto(null, new(), legacy
					.GroupBy(c => c.Title)
					.OrderBy(g => g.Min(c => c.ContentId))
					.Select(g => new BrandHighlightDto(g.Key, g.Select(c => AssetImages.Without(c.Text, hiddenImages)).ToList()))
					.ToList());
			}

			var blocks = await ReadBlocksAsync(brandId, Parse(active), ct);
			var link = blocks.Find(b => b.Type == BrandBlockTypes.Banner)?.LinkUrl?.Trim();
			var contents = blocks.Where(b => b.Type != BrandBlockTypes.Banner && b.IsActive).ToList();
			var hidden = await _db.SysAssetFiles.HiddenInAsync(contents.Select(b => b.Content ?? ""), ct);
			return new BrandPageLayoutDto(
				!string.IsNullOrEmpty(link) && SafeLink.IsAllowed(link) ? link : null,
				contents.ConvertAll(b => new BrandBlockDto(b.Type, b.ContentId, b.Title ?? "", AssetImages.Without(b.Content ?? "", hidden))),
				new());
		}

		public async Task<BrandLayoutListDto?> GetListAsync(int brandId, CancellationToken ct = default)
		{
			var list = await _db.SupBrands.AsNoTracking()
				.Where(b => b.BrandId == brandId)
				.Select(b => new BrandLayoutListDto { BrandId = b.BrandId, BrandName = b.BrandName, BannerUrl = b.Img.FileUrl })
				.FirstOrDefaultAsync(ct);
			if (list == null) return null;

			list.Layouts = await _db.SupBrandLayoutConfigs.AsNoTracking()
				.Where(l => l.BrandId == brandId)
				.OrderByDescending(l => l.IsActive).ThenByDescending(l => l.LayoutId)
				.Select(l => new BrandLayoutRowDto
				{
					LayoutId = l.LayoutId,
					LayoutVersion = l.LayoutVersion,
					IsActive = l.IsActive,
					Audit = new AuditInfoDto
					{
						CreatorId = l.Creator,
						CreatorName = _db.AspNetUsers.Where(u => u.UserNumberId == l.Creator).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						CreatedDate = l.CreatedDate,
						ReviserId = l.Reviser,
						ReviserName = _db.AspNetUsers.Where(u => u.UserNumberId == l.Reviser).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						RevisedDate = l.RevisedDate
					}
				})
				.ToListAsync(ct);
			list.LegacyCount = (await LegacyAccordionsAsync(brandId, ct)).Count;
			return list;
		}

		public async Task<BrandLayoutEditDto?> GetForEditAsync(int brandId, int layoutId, CancellationToken ct = default)
		{
			var layout = await _db.SupBrandLayoutConfigs.AsNoTracking()
				.Where(l => l.LayoutId == layoutId && l.BrandId == brandId)
				.Select(l => new { Layout = l, l.Brand.BrandName, l.Brand.ImgId, l.Brand.Img.FileUrl, IsShown = (bool?)(l.Brand.Img.IsActive && !l.Brand.Img.IsDeleted) })
				.FirstOrDefaultAsync(ct);
			if (layout == null) return null;

			var blocks = await ReadBlocksAsync(brandId, Parse(layout.Layout.LayoutJson), ct);
			// 舊的啟用版本可能沒有記錄橫幅，或記錄的不是前台現在顯示的那一張；以前台的為準，存檔時才不會把橫幅換掉
			if (layout.Layout.IsActive && layout.ImgId is { } bannerId)
			{
				var link = blocks.FirstOrDefault(b => b.Type == BrandBlockTypes.Banner)?.LinkUrl;
				blocks.RemoveAll(b => b.Type == BrandBlockTypes.Banner);
				blocks.Insert(0, BannerOf(bannerId, layout.FileUrl, layout.IsShown == true, link));
			}

			return new BrandLayoutEditDto
			{
				BrandId = brandId,
				BrandName = layout.BrandName,
				LayoutId = layoutId,
				LayoutVersion = layout.Layout.LayoutVersion ?? "",
				Version = VersionOf(layout.Layout),
				IsActive = layout.Layout.IsActive,
				Blocks = blocks
			};
		}

		public async Task<BrandLayoutEditDto?> PrepareNewAsync(int brandId, BrandLayoutSource source, int? copyFrom, CancellationToken ct = default)
		{
			BrandLayoutEditDto? form;
			if (source == BrandLayoutSource.Copy)
			{
				form = copyFrom == null ? null : await GetForEditAsync(brandId, copyFrom.Value, ct);
				if (form == null) return null;
			}
			else
			{
				var brand = await _db.SupBrands.AsNoTracking()
					.Where(b => b.BrandId == brandId)
					.Select(b => new { b.BrandName, b.ImgId, b.Img.FileUrl, IsShown = (bool?)(b.Img.IsActive && !b.Img.IsDeleted) })
					.FirstOrDefaultAsync(ct);
				if (brand == null) return null;

				form = new BrandLayoutEditDto { BrandId = brandId, BrandName = brand.BrandName };
				if (source == BrandLayoutSource.Current)
				{
					if (brand.ImgId != null) form.Blocks.Add(BannerOf(brand.ImgId.Value, brand.FileUrl, brand.IsShown == true));
					form.Blocks.AddRange((await LegacyAccordionsAsync(brandId, ct)).Select(BlockOf));
				}
			}

			form.LayoutId = 0;
			form.Version = 0;
			form.IsActive = false;
			form.Blocks.ForEach(b => b.ContentId = 0);
			form.LayoutVersion = NextVersion(await _db.SupBrandLayoutConfigs
				.Where(l => l.BrandId == brandId).Select(l => l.LayoutVersion).ToListAsync(ct));
			return form;
		}

		// 現有版本裡最大的 v主.次，次版號加一：v1.9 之後是 v1.10
		private static string NextVersion(IEnumerable<string?> names)
		{
			var latest = names
				.Select(n => System.Version.TryParse(n?.TrimStart('v', 'V'), out var v) ? v : null)
				.Max();
			return latest == null ? "v1.0" : $"v{latest.Major}.{latest.Minor + 1}";
		}

		// 沒有放進任何版本的重點說明，也就是版面功能上線前留下的內容
		private async Task<List<SupBrandAccordionContent>> LegacyAccordionsAsync(int brandId, CancellationToken ct)
		{
			var used = (await _db.SupBrandLayoutConfigs.Where(l => l.BrandId == brandId).Select(l => l.LayoutJson).ToListAsync(ct))
				.SelectMany(json => IdsOf(Parse(json), BrandBlockTypes.Accordion))
				.ToList();
			return await _db.SupBrandAccordionContents.AsNoTracking()
				.Where(c => c.BrandId == brandId && c.IsActive && !used.Contains(c.ContentId))
				.OrderBy(c => c.OrderSeq).ThenBy(c => c.ContentId)
				.ToListAsync(ct);
		}

		private async Task<List<BrandLayoutBlockDto>> ReadBlocksAsync(int brandId, List<LayoutItem> items, CancellationToken ct)
		{
			var accordionIds = IdsOf(items, BrandBlockTypes.Accordion);
			var articleIds = IdsOf(items, BrandBlockTypes.Article);
			var fileIds = IdsOf(items, BrandBlockTypes.Banner);
			var accordions = await _db.SupBrandAccordionContents.AsNoTracking()
				.Where(c => c.BrandId == brandId && accordionIds.Contains(c.ContentId)).ToDictionaryAsync(c => c.ContentId, ct);
			var articles = await _db.SupBrandArticles.AsNoTracking()
				.Where(c => c.BrandId == brandId && articleIds.Contains(c.ContentId)).ToDictionaryAsync(c => c.ContentId, ct);
			var files = await _db.SysAssetFiles.AsNoTracking()
				.Where(f => fileIds.Contains(f.FileId))
				.ToDictionaryAsync(f => f.FileId, f => new { f.FileUrl, IsShown = f.IsActive && !f.IsDeleted }, ct);

			// 內容已經不存在的區塊略過；前台只有一個橫幅位置，只取第一個
			var blocks = new List<BrandLayoutBlockDto>();
			foreach (var item in items)
			{
				if (item.Is(BrandBlockTypes.Accordion) && accordions.TryGetValue(item.ContentId, out var accordion))
					blocks.Add(BlockOf(accordion));
				else if (item.Is(BrandBlockTypes.Article) && articles.TryGetValue(item.ContentId, out var article))
					blocks.Add(new BrandLayoutBlockDto
					{
						Type = BrandBlockTypes.Article,
						ContentId = article.ContentId,
						Title = article.ContentTitle,
						Content = HtmlWhitelist.SanitizeRichForDisplay(article.Content),
						IsActive = article.IsActive
					});
				else if (item.Is(BrandBlockTypes.Banner) && files.TryGetValue(item.ContentId, out var file) && blocks.All(b => b.Type != BrandBlockTypes.Banner))
					blocks.Insert(0, BannerOf(item.ContentId, file.FileUrl, file.IsShown, item.LinkUrl));
			}
			return blocks;
		}

		private static BrandLayoutBlockDto BannerOf(int fileId, string? url, bool isShown, string? link = null)
			=> new() { Type = BrandBlockTypes.Banner, FileId = fileId, FileUrl = url, IsHidden = !isShown, LinkUrl = link };

		private static BrandLayoutBlockDto BlockOf(SupBrandAccordionContent content) => new()
		{
			Type = BrandBlockTypes.Accordion,
			ContentId = content.ContentId,
			Title = content.ContentTitle,
			Content = HtmlWhitelist.SanitizeRichForDisplay(content.Content),
			IsActive = content.IsActive
		};

		#endregion

		#region 存檔

		public async Task<(int LayoutId, List<FieldError> Errors)> SaveAsync(BrandLayoutEditDto form, int userId, CancellationToken ct = default)
		{
			var name = form.LayoutVersion.Trim();
			var errors = await CheckAsync(form, name, ct);
			if (errors.Count > 0) return (0, errors);

			var now = TaiwanTime.Now;
			await using var transaction = await _db.Database.BeginTransactionAsync(ct);

			SupBrandLayoutConfig layout;
			var oldItems = new List<LayoutItem>();
			if (form.LayoutId == 0)
			{
				layout = new SupBrandLayoutConfig { BrandId = form.BrandId, LayoutJson = "[]", LayoutVersion = name, Creator = userId, CreatedDate = now };
				_db.SupBrandLayoutConfigs.Add(layout);
				await _db.SaveChangesAsync(ct);
			}
			else
			{
				// 先用打開時的異動時間佔住這一列，兩個人同時存檔時後面的會等到前面做完再判斷
				var opened = new DateTime(form.Version);
				var locked = await _db.SupBrandLayoutConfigs
					.Where(l => l.LayoutId == form.LayoutId && l.BrandId == form.BrandId && (l.RevisedDate ?? l.CreatedDate) == opened)
					.ExecuteUpdateAsync(set => set
						.SetProperty(l => l.LayoutVersion, name)
						.SetProperty(l => l.Reviser, userId)
						.SetProperty(l => l.RevisedDate, now), ct);
				if (locked == 0)
				{
					throw new UserFacingException(
						await _db.SupBrandLayoutConfigs.AnyAsync(l => l.LayoutId == form.LayoutId && l.BrandId == form.BrandId, ct) ? Changed : NotFound);
				}
				layout = await _db.SupBrandLayoutConfigs.FirstAsync(l => l.LayoutId == form.LayoutId, ct);
				oldItems = Parse(layout.LayoutJson);
			}

			var own = await OwnItemsAsync(form.BrandId, layout.LayoutId, oldItems, ct);
			var items = await SaveBlocksAsync(form, own, userId, now, ct);
			await DeleteContentsAsync(own.Except(items), ct);

			layout.LayoutJson = JsonSerializer.Serialize(items, JsonOptions);
			await _db.SaveChangesAsync(ct);
			if (layout.IsActive) await SyncBannerAsync(form.BrandId, items, ct);
			await transaction.CommitAsync(ct);
			return (layout.LayoutId, errors);
		}

		private async Task<List<FieldError>> CheckAsync(BrandLayoutEditDto form, string name, CancellationToken ct)
		{
			var brand = await _db.SupBrands.Where(b => b.BrandId == form.BrandId).Select(b => new { b.ImgId }).FirstOrDefaultAsync(ct)
				?? throw new UserFacingException("找不到這個品牌，可能已經被刪除");
			if (form.Blocks.Count > MaxBlocks)
				throw new UserFacingException($"一個版面最多 {MaxBlocks} 個區塊");
			if (form.Blocks.Count(b => b.Type == BrandBlockTypes.Banner) > 1)
				throw new UserFacingException("品牌頁只有一個橫幅位置，請刪掉多的橫幅");

			var errors = new List<FieldError>();
			if (await _db.SupBrandLayoutConfigs.AnyAsync(l => l.BrandId == form.BrandId && l.LayoutVersion == name && l.LayoutId != form.LayoutId, ct))
				errors.Add(new FieldError(nameof(form.LayoutVersion), $"已經有「{name}」這個版本，請換一個名稱"));

			var bannerIds = form.Blocks.Where(b => b.Type == BrandBlockTypes.Banner && b.FileId != null).Select(b => b.FileId!.Value).ToList();
			var existing = await _db.SysAssetFiles.Where(f => bannerIds.Contains(f.FileId) && !f.IsDeleted).Select(f => f.FileId).ToListAsync(ct);
			var showable = await _db.SysAssetFiles.Where(f => bannerIds.Contains(f.FileId)).ShowableImages().Select(f => f.FileId).ToListAsync(ct);
			// 這個版本原本用的、前台現在掛著的橫幅不擋，改文字時不用先換圖
			var kept = BannerIdsIn(await _db.SupBrandLayoutConfigs
				.Where(l => l.LayoutId == form.LayoutId && l.BrandId == form.BrandId).Select(l => l.LayoutJson).FirstOrDefaultAsync(ct));
			if (brand.ImgId is { } current) kept.Add(current);
			for (var i = 0; i < form.Blocks.Count; i++)
			{
				var block = form.Blocks[i];
				void Add(string field, string message) => errors.Add(new FieldError($"Blocks[{i}].{field}", message));

				switch (block.Type)
				{
					case BrandBlockTypes.Banner:
						if (block.FileId is not { } fileId || !existing.Contains(fileId))
							Add(nameof(block.FileId), block.FileId == null ? "請選擇橫幅圖片" : "這張圖片已經從系統檔案刪除，請換一張");
						else if (!showable.Contains(fileId) && !kept.Contains(fileId))
							Add(nameof(block.FileId), AssetImages.NotImage);
						block.LinkUrl = string.IsNullOrWhiteSpace(block.LinkUrl) ? null : block.LinkUrl.Trim();
						if (block.LinkUrl != null && (block.LinkUrl.Length > MaxLinkLength || !SafeLink.IsAllowed(block.LinkUrl)))
							Add(nameof(block.LinkUrl), $"請填 http://、https:// 開頭的網址或站內路徑（例如 /products），最多 {MaxLinkLength} 字");
						break;

					case BrandBlockTypes.Accordion or BrandBlockTypes.Article:
						block.Title = block.Title?.Trim() ?? "";
						if (block.Title.Length == 0) Add(nameof(block.Title), "請填標題");
						else if (block.Title.Length > MaxTitleLength) Add(nameof(block.Title), $"標題最多 {MaxTitleLength} 字");
						if (block.Content?.Length > HtmlWhitelist.MaxLength) Add(nameof(block.Content), $"內容過長，最多 {HtmlWhitelist.MaxLength:N0} 字（含格式）");
						else block.Content = HtmlWhitelist.SanitizeRich(block.Content);
						break;

					default:
						throw new UserFacingException($"第 {i + 1} 個區塊的種類不支援，請重新整理再試");
				}
			}
			return errors;
		}

		/// <summary>只屬於這個版本的重點說明與文章。早期複製版本時會共用同一筆內容，那些不能改也不能刪</summary>
		private async Task<List<LayoutItem>> OwnItemsAsync(int brandId, int layoutId, List<LayoutItem> items, CancellationToken ct)
		{
			var others = (await _db.SupBrandLayoutConfigs
					.Where(l => l.BrandId == brandId && l.LayoutId != layoutId).Select(l => l.LayoutJson).ToListAsync(ct))
				.SelectMany(Parse)
				.ToList();
			return items
				.Where(i => !i.Is(BrandBlockTypes.Banner) && !others.Any(o => o.Is(i.Type) && o.ContentId == i.ContentId))
				.Select(i => new LayoutItem(i.Type, i.ContentId))
				.Distinct()
				.ToList();
		}

		// 屬於這個版本的內容就地更新，其他一律新增，順序照表單
		private async Task<List<LayoutItem>> SaveBlocksAsync(BrandLayoutEditDto form, List<LayoutItem> own, int userId, DateTime now, CancellationToken ct)
		{
			var accordionIds = IdsOf(own, BrandBlockTypes.Accordion);
			var articleIds = IdsOf(own, BrandBlockTypes.Article);
			var accordions = await _db.SupBrandAccordionContents.Where(c => accordionIds.Contains(c.ContentId)).ToDictionaryAsync(c => c.ContentId, ct);
			var articles = await _db.SupBrandArticles.Where(c => articleIds.Contains(c.ContentId)).ToDictionaryAsync(c => c.ContentId, ct);

			var saved = new List<Func<LayoutItem>>();
			for (var i = 0; i < form.Blocks.Count; i++)
			{
				var block = form.Blocks[i];
				if (block.Type == BrandBlockTypes.Banner)
				{
					saved.Add(() => new LayoutItem(block.Type, block.FileId!.Value, block.LinkUrl));
				}
				else if (block.Type == BrandBlockTypes.Accordion)
				{
					// Remove：同一筆內容在表單裡出現兩次時，第二次當成新的
					if (accordions.Remove(block.ContentId, out var row))
					{
						row.Reviser = userId;
						row.RevisedDate = now;
					}
					else
					{
						row = new SupBrandAccordionContent { BrandId = form.BrandId, Creator = userId, CreatedDate = now };
						_db.SupBrandAccordionContents.Add(row);
					}
					row.ContentTitle = block.Title;
					row.Content = block.Content;
					row.OrderSeq = i;
					row.IsActive = block.IsActive;
					saved.Add(() => new LayoutItem(block.Type, row.ContentId));
				}
				else
				{
					if (articles.Remove(block.ContentId, out var row))
					{
						row.Reviser = userId;
						row.RevisedDate = now;
					}
					else
					{
						row = new SupBrandArticle { BrandId = form.BrandId, Creator = userId, CreatedDate = now };
						_db.SupBrandArticles.Add(row);
					}
					row.ContentTitle = block.Title;
					row.Content = block.Content;
					row.OrderSeq = i;
					row.IsActive = block.IsActive;
					saved.Add(() => new LayoutItem(block.Type, row.ContentId));
				}
			}

			// 新增的內容存檔後才有編號
			await _db.SaveChangesAsync(ct);
			return saved.Select(item => item()).ToList();
		}

		private async Task DeleteContentsAsync(IEnumerable<LayoutItem> removed, CancellationToken ct)
		{
			var items = removed.ToList();
			var accordionIds = IdsOf(items, BrandBlockTypes.Accordion);
			var articleIds = IdsOf(items, BrandBlockTypes.Article);
			if (accordionIds.Count > 0) await _db.SupBrandAccordionContents.Where(c => accordionIds.Contains(c.ContentId)).ExecuteDeleteAsync(ct);
			if (articleIds.Count > 0) await _db.SupBrandArticles.Where(c => articleIds.Contains(c.ContentId)).ExecuteDeleteAsync(ct);
		}

		#endregion

		#region 啟用、停用、刪除

		public async Task ActivateAsync(int brandId, int layoutId, int userId, CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			await using var transaction = await _db.Database.BeginTransactionAsync(ct);

			// 停用原本的與啟用這一個寫在同一句，中間不會有「一個都沒啟用」或「兩個都啟用」的時候
			await _db.SupBrandLayoutConfigs
				.Where(l => l.BrandId == brandId && (l.IsActive || l.LayoutId == layoutId))
				.ExecuteUpdateAsync(set => set
					.SetProperty(l => l.IsActive, l => l.LayoutId == layoutId)
					.SetProperty(l => l.Reviser, userId)
					.SetProperty(l => l.RevisedDate, now), ct);

			// 改完狀態才讀內容：那一列已經鎖住，讀到的不會是別人存檔前的舊橫幅。找不到時整個交易不會提交
			var json = await _db.SupBrandLayoutConfigs
				.Where(l => l.LayoutId == layoutId && l.BrandId == brandId).Select(l => l.LayoutJson).FirstOrDefaultAsync(ct)
				?? throw new UserFacingException(NotFound);
			await SyncBannerAsync(brandId, Parse(json), ct);
			await transaction.CommitAsync(ct);
		}

		// 前台的橫幅跟著啟用中的版本；版本裡沒有橫幅，前台就不顯示
		private Task SyncBannerAsync(int brandId, List<LayoutItem> items, CancellationToken ct)
		{
			var fileId = items.FirstOrDefault(i => i.Is(BrandBlockTypes.Banner))?.ContentId;
			return _db.SupBrands.Where(b => b.BrandId == brandId).ExecuteUpdateAsync(set => set.SetProperty(b => b.ImgId, fileId), ct);
		}

		public async Task DeactivateAsync(int brandId, int layoutId, int userId, CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			var updated = await _db.SupBrandLayoutConfigs
				.Where(l => l.LayoutId == layoutId && l.BrandId == brandId)
				.ExecuteUpdateAsync(set => set
					.SetProperty(l => l.IsActive, false)
					.SetProperty(l => l.Reviser, userId)
					.SetProperty(l => l.RevisedDate, now), ct);
			if (updated == 0) throw new UserFacingException(NotFound);
		}

		public async Task DeleteAsync(int brandId, int layoutId, CancellationToken ct = default)
		{
			await using var transaction = await _db.Database.BeginTransactionAsync(ct);
			var layout = await _db.SupBrandLayoutConfigs.FirstOrDefaultAsync(l => l.LayoutId == layoutId && l.BrandId == brandId, ct)
				?? throw new UserFacingException(NotFound);
			var own = await OwnItemsAsync(brandId, layoutId, Parse(layout.LayoutJson), ct);

			// 讀取之後才被啟用的也擋得到
			if (await _db.SupBrandLayoutConfigs.Where(l => l.LayoutId == layoutId && !l.IsActive).ExecuteDeleteAsync(ct) == 0)
				throw new UserFacingException("前台正在使用這個版本，請先啟用別的版本或停用它");
			await DeleteContentsAsync(own, ct);
			await transaction.CommitAsync(ct);
		}

		#endregion

		private static long VersionOf(SupBrandLayoutConfig layout) => (layout.RevisedDate ?? layout.CreatedDate).Ticks;
	}
}
