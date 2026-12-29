using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common.SYS;

namespace tHerdBackend.Services.CNT
{
	/// <summary>前台的健康文章：只看得到已經發布的</summary>
	public class ArticleService
	{
		private const int MaxPageSize = 48;
		private const int MaxKeywordLength = 100;
		private const int RecommendedCount = 3;
		private const int ExcerptLength = 80;

		// 清單只要開頭幾十個字，不用把整段內容讀出來；HTML 標籤很佔字數，所以多讀一些
		private const int ExcerptSourceLength = 4000;

		private readonly tHerdDBContext _db;

		public ArticleService(tHerdDBContext db) => _db = db;

		private IQueryable<CntPage> Published => _db.CntPages.AsNoTracking().Where(p => !p.IsDeleted && p.Status == ArticleCodes.Published);

		/// <summary>這位會員打得開的文章：發布中的，加上他買過而已經下架的</summary>
		private IQueryable<CntPage> ReadableBy(int? userNumberId) => _db.CntPages.AsNoTracking().Where(p => !p.IsDeleted
			&& (p.Status == ArticleCodes.Published
				|| (p.Status == ArticleCodes.Archived && userNumberId != null && p.CntPurchases.Any(b => b.UserNumberId == userNumberId && b.IsPaid))));

		/// <summary>有文章的分類與篇數</summary>
		public Task<List<ArticleCategoryDto>> GetCategoriesAsync(CancellationToken ct = default)
			=> _db.CntPageTypes.AsNoTracking()
				.OrderBy(t => t.PageTypeId)
				.Select(t => new ArticleCategoryDto
				{
					Id = t.PageTypeId,
					Name = t.TypeName,
					ArticleCount = t.CntPages.Count(p => !p.IsDeleted && p.Status == ArticleCodes.Published)
				})
				.Where(t => t.ArticleCount > 0)
				.ToListAsync(ct);

		/// <summary>文章清單，新的在前面。頁碼超過最後一頁時給最後一頁</summary>
		public async Task<PagedResult<ArticleCardDto>> SearchAsync(int? categoryId, string? keyword, int page, int pageSize, CancellationToken ct = default)
		{
			pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
			var articles = Published;
			if (categoryId is { } type) articles = articles.Where(p => p.PageTypeId == type);

			keyword = keyword?.Trim();
			if (keyword is { Length: > MaxKeywordLength }) keyword = keyword[..MaxKeywordLength];
			if (!string.IsNullOrEmpty(keyword)) articles = articles.Where(p => p.Title.Contains(keyword));

			var total = await articles.CountAsync(ct);
			page = Paging.Clamp(page, total, pageSize);
			var rows = await articles
				.OrderByDescending(p => p.PublishedDate).ThenByDescending(p => p.PageId)
				.Skip((page - 1) * pageSize).Take(pageSize)
				.Select(ToRow).ToListAsync(ct);
			return new(rows.Select(ToCard), total, page, pageSize);
		}

		/// <summary>前台標籤頁的標籤；不存在或停用是 null</summary>
		public Task<TagInfoDto?> FindTagAsync(int tagId, CancellationToken ct = default)
			=> _db.CntTags.AsNoTracking()
				.Where(t => t.TagId == tagId && t.IsActive)
				.Select(t => new TagInfoDto { TagId = t.TagId, TagName = t.TagName })
				.FirstOrDefaultAsync(ct);

		/// <summary>一篇文章與三篇推薦文章；不存在或這位會員不能看是 null</summary>
		public async Task<ArticleViewDto?> FindAsync(int pageId, int? userNumberId, CancellationToken ct = default)
		{
			var found = await ReadableBy(userNumberId).Where(p => p.PageId == pageId).Select(p => new
			{
				p.PageTypeId,
				p.PreviewLength,
				HasPurchased = userNumberId != null && p.CntPurchases.Any(b => b.UserNumberId == userNumberId && b.IsPaid),
				Article = new ArticleViewDto
				{
					PageId = p.PageId,
					Title = p.Title,
					CategoryName = p.PageType.TypeName,
					PublishedDate = p.PublishedDate,
					IsPaidContent = p.IsPaidContent,
					Price = p.Price,
					IsArchived = p.Status == ArticleCodes.Archived,
					Tags = p.CntPageTags.Where(t => t.Tag.IsActive).OrderBy(t => t.Tag.TagName)
						.Select(t => new ArticleTagDto
						{
							TagId = t.TagId,
							TagName = t.Tag.TagName,
							HasProducts = t.Tag.CntProductTags.Any(x => x.IsVisible && !x.IsDeleted && x.Product.IsPublished)
						}).ToList()
				}
			}).FirstOrDefaultAsync(ct);
			if (found == null) return null;

			var article = found.Article;
			article.CanView = !article.IsPaidContent || found.HasPurchased;

			var blocks = await _db.CntPageBlocks.AsNoTracking()
				.Where(b => b.PageId == pageId && b.Content != null && b.Content != "" && (b.Img == null || (b.Img.IsActive && !b.Img.IsDeleted)))
				.OrderBy(b => b.OrderSeq).ThenBy(b => b.PageBlockId)
				.Select(b => new ArticleContentDto { Type = b.BlockType, Content = b.Content, Alt = b.Img.AltText ?? "" })
				.ToListAsync(ct);
			if (article.CanView)
			{
				foreach (var block in blocks) block.Content = CntBlockContent.ToSafeContent(block.Type, block.Content);
				var texts = blocks.Where(b => b.Type == BlockCodes.RichText).ToList();
				var hidden = await _db.SysAssetFiles.HiddenInAsync(texts.Select(b => b.Content), ct);
				foreach (var text in texts) text.Content = AssetImages.Without(text.Content, hidden);
				article.Blocks = blocks.Where(b => b.Content.Length > 0).ToList();
			}
			else
			{
				article.Preview = CntBlockContent.Preview(blocks.Where(b => b.Type == BlockCodes.RichText).Select(b => b.Content),
					found.PreviewLength ?? ArticleEditDto.DefaultPreviewLength);
			}

			article.Recommended = await RecommendAsync(pageId, found.PageTypeId, article.Tags.Select(t => t.TagId).ToList(), ct);
			return article;
		}

		// 相同標籤多的優先，再來是同一個分類，最後看發布時間
		private async Task<List<ArticleCardDto>> RecommendAsync(int pageId, int typeId, List<int> tagIds, CancellationToken ct)
		{
			var rows = await Published
				.Where(p => p.PageId != pageId)
				.OrderByDescending(p => p.CntPageTags.Count(t => tagIds.Contains(t.TagId)))
				.ThenByDescending(p => p.PageTypeId == typeId)
				.ThenByDescending(p => p.PublishedDate).ThenByDescending(p => p.PageId)
				.Take(RecommendedCount)
				.Select(ToRow).ToListAsync(ct);
			return rows.Select(ToCard).ToList();
		}

		private sealed record Row(int PageId, string Title, string CategoryName, DateTime? PublishedDate, bool IsPaidContent, int? PreviewLength, string? FirstText, string? FirstImage);

		private static readonly Expression<Func<CntPage, Row>> ToRow = p => new Row(
			p.PageId, p.Title, p.PageType.TypeName, p.PublishedDate, p.IsPaidContent, p.PreviewLength,
			p.CntPageBlocks.Where(b => b.BlockType == BlockCodes.RichText && b.Content != null && b.Content != "")
				.OrderBy(b => b.OrderSeq).Select(b => b.Content.Substring(0, ExcerptSourceLength)).FirstOrDefault(),
			p.CntPageBlocks.Where(b => b.BlockType == BlockCodes.Image && b.Content != null && b.Content != "" && (b.Img == null || (b.Img.IsActive && !b.Img.IsDeleted)))
				.OrderBy(b => b.OrderSeq).Select(b => b.Content).FirstOrDefault());

		private static ArticleCardDto ToCard(Row row) => new()
		{
			PageId = row.PageId,
			Title = row.Title,
			CategoryName = row.CategoryName,
			PublishedDate = row.PublishedDate,
			IsPaidContent = row.IsPaidContent,
			// 付費文章不能露出比試閱還多的字
			Excerpt = row.IsPaidContent
				? CntBlockContent.Preview([row.FirstText], Math.Min(ExcerptLength, row.PreviewLength ?? ArticleEditDto.DefaultPreviewLength))
				: CntBlockContent.Excerpt([row.FirstText], ExcerptLength),
			CoverImage = CntBlockContent.TryNormalizeUrl(row.FirstImage, allowRelative: false, out var url) ? url : null
		};
	}
}
