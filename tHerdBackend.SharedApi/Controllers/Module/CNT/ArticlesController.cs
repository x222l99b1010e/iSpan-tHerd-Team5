using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.CNT;

namespace tHerdBackend.SharedApi.Controllers.Module.CNT
{
	/// <summary>前台健康文章</summary>
	[ApiController]
	[Route("api/cnt/articles")]
	public class ArticlesController : ControllerBase
	{
		private readonly ArticleService _articles;

		public ArticlesController(ArticleService articles) => _articles = articles;

		[HttpGet("categories")]
		public async Task<ApiResponse<List<ArticleCategoryDto>>> GetCategories(CancellationToken ct)
			=> ApiResponse<List<ArticleCategoryDto>>.Ok(await _articles.GetCategoriesAsync(ct));

		[HttpGet]
		public async Task<ApiResponse<PagedResult<ArticleCardDto>>> Search([FromQuery] int? categoryId, [FromQuery] string? keyword,
			[FromQuery] int page = 1, [FromQuery] int pageSize = 12, CancellationToken ct = default)
			=> ApiResponse<PagedResult<ArticleCardDto>>.Ok(await _articles.SearchAsync(categoryId, keyword, page, pageSize, ct));

		[HttpGet("{id:int}")]
		public async Task<IActionResult> Find(int id, [FromServices] ICurrentUserService user, CancellationToken ct)
		{
			var member = user.TryGetUserNumberId();
			if (await _articles.FindAsync(id, member, ct) is { } article) return Ok(ApiResponse<ArticleViewDto>.Ok(article));
			return NotFound(ApiResponse<ArticleViewDto>.Fail("這篇文章不存在或已經下架" + (member == null ? "。如果您買過這篇文章，請先登入" : "")));
		}
	}
}
