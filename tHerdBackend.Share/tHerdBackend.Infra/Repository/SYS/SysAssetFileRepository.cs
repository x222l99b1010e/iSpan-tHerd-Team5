using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Repository.SYS
{
	public class SysAssetFileRepository : ISysAssetFileRepository
	{
		// 超過 30 MB 的影片分段傳，每段 20 MB
		private const long ChunkThreshold = 30L * 1024 * 1024;
		private const int ChunkSize = 20 * 1024 * 1024;

		// 前台上傳等 60 秒就放棄，要在那之前結束，才來得及說明圖片沒有存成。套件自己的 Timeout 對上傳沒有作用
		private static readonly TimeSpan ImageTimeLimit = TimeSpan.FromSeconds(40);

		private readonly Cloudinary _cloudinary;
		private readonly tHerdDBContext _db;
		private readonly IWebHostEnvironment _env;
		private readonly ILogger<SysAssetFileRepository> _logger;

		public SysAssetFileRepository(Cloudinary cloudinary, tHerdDBContext db, IWebHostEnvironment env, ILogger<SysAssetFileRepository> logger)
		{
			_cloudinary = cloudinary;
			_db = db;
			_env = env;
			_logger = logger;
		}

		/// <summary>檔案存好之後的位置與尺寸；DiskPath 只有放在這台主機時才有</summary>
		private sealed record StoredFile(string Key, string Url, int? Width = null, int? Height = null, string? DiskPath = null);

		public async Task<AssetUploadResult> AddFilesAsync(AssetFileUploadDto upload, CancellationToken ct = default)
		{
			// 代號會變成雲端路徑與主機上的資料夾
			if (!AssetUploadRules.IsValidSegment(upload.ModuleId) || !AssetUploadRules.IsValidSegment(upload.ProgId))
				throw new UserFacingException("模組或程式代號不正確");

			var folderId = await GetOrCreateFolderAsync(upload.ProgId, await GetOrCreateFolderAsync(upload.ModuleId, null, ct), ct);
			var saved = new List<(SysAssetFile File, string? DiskPath)>();
			var failed = new List<string>();

			foreach (var item in upload.Meta)
			{
				try
				{
					var stored = upload.IsExternal
						? await UploadToCloudAsync(item.File, $"{upload.ModuleId}/{upload.ProgId}/", ct)
						: await SaveToDiskAsync(item.File, upload, ct);
					saved.Add((ToEntity(item, stored, upload.IsExternal, folderId), stored.DiskPath));
				}
				catch (OperationCanceledException) when (ct.IsCancellationRequested)
				{
					break;
				}
				catch (Exception ex)
				{
					_logger.LogError(ex, "上傳失敗 {Module}/{Prog} {FileName}", upload.ModuleId, upload.ProgId, item.File.FileName);
					failed.Add(Path.GetFileName(item.File.FileName));
				}
			}

			// 已經存好的檔案一定要登記，中途取消也一樣，不然會留下圖庫看不到的檔案
			_db.SysAssetFiles.AddRange(saved.Select(s => s.File));
			try
			{
				await _db.SaveChangesAsync(CancellationToken.None);
			}
			catch
			{
				foreach (var path in saved.Select(s => s.DiskPath).OfType<string>()) File.Delete(path);
				throw;
			}
			return new AssetUploadResult(saved.Select(s => new UploadedAsset(s.File.FileId, s.File.FileUrl)).ToList(), failed);
		}

		private static SysAssetFile ToEntity(AssetFileDetailsDto item, StoredFile stored, bool isExternal, int folderId)
		{
			var extension = AssetUploadRules.GetExtension(item.File.FileName);
			return new SysAssetFile
			{
				FileKey = stored.Key,
				IsExternal = isExternal,
				FileUrl = stored.Url,
				FileExt = extension.Length is > 0 and <= 10 ? extension : null,
				MimeType = MimeTypeOf(item.File),
				Width = stored.Width,
				Height = stored.Height,
				FileSizeBytes = item.File.Length,
				AltText = item.AltText,
				Caption = item.Caption,
				CreatedDate = TaiwanTime.Now,
				IsActive = item.IsActive,
				FolderId = folderId
			};
		}

		// 瀏覽器給的類型不一定可靠，認得的副檔名以規則為準
		private static string MimeTypeOf(IFormFile file)
			=> AssetUploadRules.Types.TryGetValue(AssetUploadRules.GetExtension(file.FileName), out var type) ? type.MimeType : file.ContentType;

		private async Task<int> GetOrCreateFolderAsync(string name, int? parentId, CancellationToken ct)
		{
			var folder = await _db.SysFolders.FirstOrDefaultAsync(f => f.ParentId == parentId && f.FolderName == name, ct);
			if (folder != null) return folder.FolderId;

			folder = new SysFolder { FolderName = name, ParentId = parentId, IsActive = true };
			_db.SysFolders.Add(folder);
			await _db.SaveChangesAsync(ct);
			return folder.FolderId;
		}

		private async Task<StoredFile> SaveToDiskAsync(IFormFile file, AssetFileUploadDto upload, CancellationToken ct)
		{
			var name = $"{Guid.NewGuid():N}.{AssetUploadRules.GetExtension(file.FileName)}";
			var folder = Path.Combine(_env.WebRootPath, "uploads", upload.ModuleId, upload.ProgId);
			var path = Path.Combine(folder, name);
			Directory.CreateDirectory(folder);
			try
			{
				await using var target = new FileStream(path, FileMode.CreateNew);
				await file.CopyToAsync(target, ct);
			}
			catch
			{
				File.Delete(path);
				throw;
			}
			var key = $"{upload.ModuleId}/{upload.ProgId}/{name}";
			return new StoredFile(key, $"/uploads/{key}", DiskPath: path);
		}

		private async Task<StoredFile> UploadToCloudAsync(IFormFile file, string folder, CancellationToken ct)
		{
			var publicId = $"{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}";
			await using var stream = file.OpenReadStream();
			var source = new FileDescription(file.FileName, stream);
			var mimeType = MimeTypeOf(file);

			if (mimeType.StartsWith("image/"))
			{
				using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
				limit.CancelAfter(ImageTimeLimit);
				var image = await _cloudinary.UploadAsync(new ImageUploadParams { File = source, Folder = folder, PublicId = publicId }, limit.Token);
				return new StoredFile(publicId, UrlOf(image), image.Width, image.Height);
			}
			if (mimeType.StartsWith("video/"))
			{
				var settings = new VideoUploadParams { File = source, Folder = folder, PublicId = publicId };
				var video = file.Length > ChunkThreshold
					? await _cloudinary.UploadLargeAsync(settings, ChunkSize, ct)
					: await _cloudinary.UploadAsync(settings, ct);
				return new StoredFile(publicId, UrlOf(video), video.Width, video.Height);
			}
			var raw = await _cloudinary.UploadAsync(new RawUploadParams { File = source, Folder = folder, PublicId = publicId }, "raw", ct);
			return new StoredFile(publicId, UrlOf(raw));
		}

		private static string UrlOf(UploadResult result)
			=> result.SecureUrl?.ToString() ?? throw new InvalidOperationException("Cloudinary 沒有回傳網址：" + result.Error?.Message);

		public Task DeleteImage(int fileId, CancellationToken ct = default)
			=> _db.SysAssetFiles.Where(f => f.FileId == fileId)
				.ExecuteUpdateAsync(set => set.SetProperty(f => f.IsDeleted, true).SetProperty(f => f.IsActive, false).SetProperty(f => f.RevisedDate, TaiwanTime.Now), ct);
	}
}
