using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Interfaces.SYS;

namespace tHerdBackend.Tests.Support
{
	/// <summary>代替真的上傳，只記下要放在哪個資料夾</summary>
	public sealed class FakeUploads : ISysAssetFileRepository
	{
		public List<string> Folders { get; } = [];

		public Task<AssetUploadResult> AddFilesAsync(AssetFileUploadDto upload, CancellationToken ct = default)
		{
			Folders.Add($"{upload.ModuleId}/{upload.ProgId}");
			return Task.FromResult(new AssetUploadResult([new UploadedAsset(1, "/test.png")], []));
		}

		public Task DeleteImage(int fileId, CancellationToken ct = default) => throw new NotSupportedException();
	}
}
