using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace tHerdBackend.Core.DTOs.SUP.Brand
{
	public class UploadByUrlDto
	{
		[Required]
		public string ImageUrl { get; set; }
		public string BlockType { get; set; }
		public string AltText { get; set; }
		public string Caption { get; set; }


		public string? IsActive { get; set; }

		// 字串轉布林
		[JsonIgnore]
		public bool IsActiveBool =>
			IsActive?.ToLower() == "true" || IsActive == "1";
	}
}
