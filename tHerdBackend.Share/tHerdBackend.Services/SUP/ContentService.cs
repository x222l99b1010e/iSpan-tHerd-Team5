using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.Interfaces.SUP;

namespace tHerdBackend.Services.SUP
{
	public class ContentService : IContentService
	{
		private readonly IServiceProvider _serviceProvider; // 用於動態獲取 Repository

		public ContentService(IServiceProvider serviceProvider)
		{
			_serviceProvider = serviceProvider;
		}

		private IGenericContentRepository<TDto> GetRepository<TDto>() where TDto : class
		{
			return _serviceProvider.GetRequiredService<IGenericContentRepository<TDto>>();
		}

		public Task<Dictionary<int, TDto>> GetContentsByIdsAsync<TDto>(IReadOnlyCollection<int> contentIds) where TDto : class
		{
			return GetRepository<TDto>().GetByIdsAsync(contentIds);
		}

		/// <summary>
		/// 以交易方式 Upsert (更新或新增) 任何類型的內容。
		/// </summary>
		public async Task<int> UpsertContentAsync<TDto>(TDto dto, int brandId, int reviserId, int orderSeq)
			where TDto : class, IContentDto // 確保 TDto 實作了 IContentDto
		{
			// ContentId 大於 0 是更新，否則新增
			if (dto.ContentId > 0)
			{
				// 更新 (Update)
				dto.Reviser = reviserId;
				if (dto is BrandAccordionContentDto accordionDto) accordionDto.OrderSeq = orderSeq;
				if (dto is BrandArticleDto articleDto) articleDto.OrderSeq = orderSeq;

				await GetRepository<TDto>().UpdateAsync(dto);
				return dto.ContentId;
			}
			else
			{
				// 新增 (Create)
				dto.Creator = reviserId;
				if (dto is BrandAccordionContentDto accordionDto)
				{
					accordionDto.BrandId = brandId;
					accordionDto.OrderSeq = orderSeq;
				}
				if (dto is BrandArticleDto articleDto)
				{
					articleDto.BrandId = brandId;
					articleDto.OrderSeq = orderSeq;
				}

				return await GetRepository<TDto>().CreateAsync(dto);
			}
		}
	}
}
