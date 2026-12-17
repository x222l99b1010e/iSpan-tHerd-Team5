using Microsoft.AspNetCore.Http.HttpResults;
using System.Text.Json;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.DTOs.SUP.BrandLayout;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Services.Common;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Services.SUP;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.SUP
{
	public class BrandLayoutService : IBrandLayoutService
	{
		private readonly IBrandLayoutRepository _repo;
		private readonly JsonSerializerOptions _jsonOptions = new()
		{
			// 啟用 CamelCase (Props -> props)
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			WriteIndented = false // 儲存時不用排版，節省空間
		};
		private readonly tHerdDBContext _context; // 【新增】用於資料庫交易
		private readonly IContentService _contentService; // 【使用的通用服務】

		public BrandLayoutService(
			IBrandLayoutRepository repo,
			tHerdDBContext context,
			IContentService contentService)
		{
			_repo = repo;
			_context = context;
			_contentService = contentService;
		}

		// 品牌版面

		#region 品牌版面 - 查詢與CRUD (呼叫 Repository)

		// 查詢
		public Task<IEnumerable<BrandLayoutDto>> GetLayoutsByBrandIdAsync(int brandId)
			=> _repo.GetLayoutsByBrandIdAsync(brandId);

		public async Task<BrandLayoutDto?> GetLayoutByLayoutIdAsync(int layoutId)
			=> await _repo.GetLayoutByLayoutIdAsync(layoutId);

		public Task<BrandLayoutDto?> GetActiveLayoutAsync(int brandId)
			=> _repo.GetActiveLayoutAsync(brandId);

		public async Task<int?> GetActiveLayoutIdAsync(int brandId)
			=> await _repo.GetActiveLayoutIdAsync(brandId);

		// 新增
		public Task<int> CreateLayoutAsync(int brandId, BrandLayoutCreateDto dto)
			=> _repo.AddLayoutAsync(brandId, dto); // 呼叫 Repository 的 AddLayoutAsync

		// 更新
		public Task<bool> UpdateLayoutAsync(int layoutId, BrandLayoutUpdateDto dto)
			=> _repo.UpdateLayoutAsync(layoutId, dto);

		#endregion

		#region 品牌版面 - 狀態管理 (業務邏輯實作) 啟用、軟刪除

		// **業務邏輯：啟用指定 Layout**
		public async Task<bool> ActivateLayoutAsync(int layoutId, int reviserId)
		{
			// 1. 業務判斷：檢查目標 Layout 資訊 (使用 Repository 提供的 DTO 查詢)
			var targetInfo = await _repo.GetActivationInfoByIdAsync(layoutId);

			if (targetInfo == null)
			{
				return false; // 找不到指定 Layout
			}

			var brandId = targetInfo.BrandId;
			var now = DateTime.Now;

			// 2. 業務規則：先停用同一品牌下所有舊版
			if (targetInfo.IsActive == false)
			{
				// 使用 Repository 底層的高效批量停用操作
				await _repo.BulkDeactivateAllActiveByBrandIdAsync(brandId, reviserId, now);
			}

			// 3. 業務規則：啟用指定的 Layout
			// 使用 Repository 底層的高效啟用操作
			var updatedRows = await _repo.BulkActivateLayoutAsync(layoutId, reviserId, now);

			return updatedRows > 0;
		}

		// **業務邏輯：軟刪除 Layout**
		public Task<bool> SoftDeleteLayoutAsync(int layoutId, int reviserId)
		{
			// 直接呼叫 Repository 的高效軟刪除操作
			var now = DateTime.Now;
			return _repo.SoftDeleteLayoutAsync(layoutId, reviserId, now);
		}


		#endregion

		#region 品牌版面 - 驗證 (Validation)

		/// <summary>
		/// 檢查指定品牌的版面版本號是否已存在。
		/// </summary>
		public async Task<bool> VersionExistsAsync(int brandId, string version, int? currentLayoutId)
		{
			// 直接將呼叫轉發給 Repository 層處理
			return await _repo.VersionExistsAsync(brandId, version, currentLayoutId);
		}

		#endregion

		#region  品牌版面 - JSON 處理

		public List<BaseLayoutBlockDto> DeserializeLayout(string layoutJson)
		{
			if (string.IsNullOrWhiteSpace(layoutJson))
				return new List<BaseLayoutBlockDto>();

			// 【核心修正】檢查並移除多餘的跳脫字元
			// 這是因為資料庫/EF Core 傳輸時將標準 JSON 字符串中的 " 轉換成了 \"
			// 這裡我們需要將其反轉，讓 JsonSerializer 能夠正確解析。
			string cleanJson = layoutJson.Replace("\\\"", "\"");

			try
			{					
				// 重新使用 JsonSerializer 進行反序列化
				var blocks = JsonSerializer.Deserialize<List<BaseLayoutBlockDto>>(cleanJson, _jsonOptions)
					?? new List<BaseLayoutBlockDto>();

				// 遍歷所有反序列化後的區塊，並強制賦予一個新的、唯一的 ID。
				foreach (var block in blocks)
				{
					// 使用 Guid 或其他唯一字串生成器確保 ID 的唯一性
					block.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
				}

				// 【核心修正點】過濾掉所有反序列化失敗或為 null 的元素，確保陣列乾淨
				return blocks.Where(b => b != null).ToList();
			}
			catch (JsonException ex)
			{
				// 拋出一個更清晰的異常，以便追蹤
				throw new Exception($"版面設定 JSON 格式錯誤，無法解析。原始錯誤: {ex.Message}。處理後的 JSON 開頭: {layoutJson.Substring(0, Math.Min(layoutJson.Length, 50))}", ex);
			}
		}


		public string SerializeLayout(List<BaseLayoutBlockDto> blocks)
		{
			if (blocks == null || !blocks.Any())
				return "[]";

			// 將 List<BaseLayoutBlockDto> 序列化成 JSON 字串
			string json = JsonSerializer.Serialize(blocks, _jsonOptions);
			
			return json;
		}

		#endregion

		#region 舊資料讀取 (Legacy Data Loading)

		/// <summary>
		/// 處理一個品牌首次進入新版面系統的「初始狀態」。
		/// 【新增實作】獲取舊的 Accordion 內容並轉換為 BaseLayoutBlockDto 列表。
		/// 此方法會在找不到新的 LayoutJson 時被 Controller 呼叫。
		/// </summary>
		public async Task<List<BaseLayoutBlockDto>> GetLegacyAccordionBlocksAsync(int brandId)
		{
			// 1. 呼叫 Repository 獲取已排序的舊資料 DTO 列表
			var legacyContentDtos = await _repo.GetLegacyAccordionContentAsync(brandId);

			if (legacyContentDtos == null || !legacyContentDtos.Any())
			{
				return new List<BaseLayoutBlockDto>();
			}

			// 2. 將舊資料結構 (BrandAccordionContentDto) 手動映射到新的區塊 DTO 結構 (BaseLayoutBlockDto)
			var blocks = legacyContentDtos.Select(dto => new BaseLayoutBlockDto
			{
				// 為舊資料生成一個唯一的 ID，供前端 Vue 使用
				Id = $"legacy-accordion-{dto.ContentId}",
				Type = "Accordion", // 類型固定為 Accordion

				// 將完整的 DTO 作為 Props，前端 Vue可以直接使用
				Props = new AccordionPropsDto
				{
					ContentId = dto.ContentId, // 傳遞 ContentId，雖然在純 JSON 模式下可能不會直接使用
					ContentTitle = dto.ContentTitle,
					Content = dto.Content,
					ImgId = dto.ImgId
				}
			}).ToList();

			return blocks;
		}

		#endregion

		#region 處理所有儲存邏輯

		/// <summary>
		/// 【混合模式】儲存完整的版面配置。
		/// 此方法會啟動一個資料庫交易，將每個區塊的內容儲存到各自的資料表中，
		/// 然後將版面的結構（骨架）儲存到 SUP_BrandLayoutConfig 的 LayoutJson 欄位。
		/// </summary>
		/// <param name="dto">包含完整內容 JSON 的輸入 DTO。</param>
		/// <param name="reviserId">執行操作的使用者 ID。</param>
		/// <returns>最終儲存或更新的 Layout ID。</returns>
		private const int MaxBlocks = 50;

		private static string CheckTitle(string? title, int no)
		{
			var t = title?.Trim() ?? string.Empty;
			if (t.Length > 100)
				throw new UserFacingException($"第 {no} 個區塊標題最多 100 字");
			return t;
		}

		// Banner 連結：http、https 或站內相對路徑
		private static bool IsSafeLink(string url)
		{
			var u = url.Trim();
			if (u.Length > 500) return false;
			if (u.StartsWith("/") && !u.StartsWith("//")) return true;
			return Uri.TryCreate(u, UriKind.Absolute, out var abs) && (abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps);
		}

		public async Task<int> SaveHybridLayoutAsync(BrandLayoutSaveInputDto dto, int reviserId)
		{
			// 1. 啟動資料庫交易，確保所有操作的原子性
			await using var transaction = await _context.Database.BeginTransactionAsync();
			try
			{
				// 2. 前端傳來的完整區塊。任何一個區塊有問題都整筆不存（交易回滾）並告訴使用者是第幾個區塊
				var fullBlocks = dto.FullLayoutJson ?? new List<BaseLayoutBlockDto>();
				if (fullBlocks.Count > MaxBlocks)
					throw new UserFacingException($"一個版面最多 {MaxBlocks} 個區塊");
				if (string.IsNullOrWhiteSpace(dto.LayoutVersion) || dto.LayoutVersion.Trim().Length > 50)
					throw new UserFacingException("版本號必填，最多 50 字");

				var cleanLayoutItems = new List<object>(); // 用於儲存乾淨的 JSON 骨架

				// 3. 陣列索引就是 OrderSeq
				for (int i = 0; i < fullBlocks.Count; i++)
				{
					var block = fullBlocks[i];
					var no = i + 1;
					if (block == null || string.IsNullOrWhiteSpace(block.Type))
						throw new UserFacingException($"第 {no} 個區塊沒有類型");

					var propsJson = JsonSerializer.Serialize(block.Props);
					int orderSeq = i;

					try
					{
						switch (block.Type.ToLowerInvariant())
						{
							case "accordion":
								var accordionDto = JsonSerializer.Deserialize<BrandAccordionContentDto>(propsJson, _jsonOptions)
									?? throw new UserFacingException($"第 {no} 個區塊（摺疊）內容無法解析");

								accordionDto.ContentTitle = CheckTitle(accordionDto.ContentTitle, no);
								accordionDto.Content = HtmlWhitelist.Sanitize(accordionDto.Content); // 前台用 v-html 顯示，存檔前過濾
								accordionDto.BrandId = dto.BrandId;
								accordionDto.OrderSeq = orderSeq;
								accordionDto.Creator = reviserId;

								var contentId = await _contentService.UpsertContentAsync(accordionDto, dto.BrandId, reviserId, orderSeq);
								cleanLayoutItems.Add(new { type = "Accordion", contentId });
								break;

							case "banner":
								var bannerDto = JsonSerializer.Deserialize<BannerDto>(propsJson, _jsonOptions)
									?? throw new UserFacingException($"第 {no} 個區塊（Banner）內容無法解析");

								// Banner 必須有圖片
								if (string.IsNullOrWhiteSpace(bannerDto.FileUrl) || bannerDto.FileId <= 0)
									throw new UserFacingException($"第 {no} 個區塊（Banner）請先選擇圖片");
								if (!string.IsNullOrWhiteSpace(bannerDto.LinkUrl) && !IsSafeLink(bannerDto.LinkUrl))
									throw new UserFacingException($"第 {no} 個區塊（Banner）連結只能是 http、https 或站內路徑");

								if ((bannerDto.AltText?.Length ?? 0) > 300 || (bannerDto.Caption?.Length ?? 0) > 500)
									throw new UserFacingException($"第 {no} 個區塊（Banner）替代文字最多 300 字、說明最多 500 字");

								bannerDto.Creator = reviserId;
								bannerDto.Reviser = reviserId;

								// Banner 不使用 BrandId/OrderSeq，傳 0 作為佔位
								var fileId = await _contentService.UpsertContentAsync(bannerDto, 0, reviserId, 0);
								if (fileId <= 0)
									throw new UserFacingException($"第 {no} 個區塊（Banner）圖片不存在");

								cleanLayoutItems.Add(new
								{
									type = "Banner",
									contentId = fileId,
									linkUrl = bannerDto.LinkUrl
								});
								break;

							case "article":
								var articleDto = JsonSerializer.Deserialize<BrandArticleDto>(propsJson, _jsonOptions)
									?? throw new UserFacingException($"第 {no} 個區塊（文章）內容無法解析");

								articleDto.ContentTitle = CheckTitle(articleDto.ContentTitle, no);
								articleDto.Content = HtmlWhitelist.Sanitize(articleDto.Content); // 前台用 v-html 顯示，存檔前過濾
								articleDto.BrandId = dto.BrandId;
								articleDto.OrderSeq = orderSeq;
								articleDto.Creator = reviserId;

								var articleId = await _contentService.UpsertContentAsync(articleDto, dto.BrandId, reviserId, orderSeq);
								cleanLayoutItems.Add(new { type = "Article", contentId = articleId });
								break;

							default:
								throw new UserFacingException($"第 {no} 個區塊的類型「{block.Type}」不支援");
						}
					}
					catch (JsonException)
					{
						throw new UserFacingException($"第 {no} 個區塊內容格式錯誤");
					}
					catch (ArgumentException ex)
					{
						throw new UserFacingException($"第 {no} 個區塊：{ex.Message}");
					}
				}

				// 4. 序列化乾淨的、只含 ID 的 JSON 骨架
				string cleanLayoutJson = JsonSerializer.Serialize(cleanLayoutItems);
				int finalLayoutId;

				// 5. 將 JSON 骨架儲存到 SUP_BrandLayoutConfig
				if (dto.LayoutId.HasValue && dto.LayoutId.Value > 0)
				{
					// 更新現有的 Layout 紀錄
					var updated = await _repo.UpdateLayoutJsonAsync(dto.LayoutId.Value, dto.BrandId, cleanLayoutJson, dto.LayoutVersion.Trim(), reviserId);
					if (!updated)
						throw new UserFacingException("找不到這個品牌的版面");
					finalLayoutId = dto.LayoutId.Value;
				}
				else
				{
					// 建立一筆新的 Layout 紀錄
					finalLayoutId = await _repo.CreateLayoutJsonAsync(dto.BrandId, cleanLayoutJson, dto.LayoutVersion.Trim(), reviserId);
				}

				// 6. 如果所有操作都成功，提交交易
				await transaction.CommitAsync();
				return finalLayoutId;
			}
			catch (Exception)
			{
				// 7. 如果任何一步失敗，回滾所有資料庫操作
				await transaction.RollbackAsync();
				throw; // 向上拋出異常，讓 Controller 知道發生了錯誤
			}
		}

		#endregion
	}
}
