namespace tHerdBackend.Core.Interfaces.SUP
{
	// 品牌版面各類內容區塊的通用倉儲
	public interface IGenericContentRepository<TDto>
		where TDto : class // 限制 TDto 必須是類別
	{
		/// <summary>
		/// 依多個 ID 一次查回，以 ID 為鍵；不存在的 ID 不會出現在結果裡。
		/// </summary>
		Task<Dictionary<int, TDto>> GetByIdsAsync(IReadOnlyCollection<int> contentIds);

		/// <summary>
		/// 建立新的內容 DTO。
		/// </summary>
		/// <returns>新建立的 ContentId/FileId。</returns>
		Task<int> CreateAsync(TDto dto);

		/// <summary>
		/// 更新現有的內容 DTO。
		/// </summary>
		Task UpdateAsync(TDto dto);
	}
}
