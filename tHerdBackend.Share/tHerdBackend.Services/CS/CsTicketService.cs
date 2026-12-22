using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.Repositories.Interfaces.CS;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.USER;

namespace tHerdBackend.Services.CS
{
	/// <summary>會員與訪客在前台建立、查詢的客服工單（後台處理見 CsTicketAdminService）</summary>
	public class CsTicketService : ICsTicketService
	{
		private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
		{
			".jpg", ".jpeg", ".png", ".gif", ".webp"
		};

		private readonly ICsTicketRepository _repo;
		private readonly ISysAssetFileRepository _assetRepo;
		private readonly ILogger<CsTicketService> _logger;

		public CsTicketService(ICsTicketRepository repo, ISysAssetFileRepository assetRepo, ILogger<CsTicketService> logger)
		{
			_repo = repo;
			_assetRepo = assetRepo;
			_logger = logger;
		}

		public async Task<int> CreateAsync(TicketIn input, IFormFile? image, int? userNumberId, string? accountEmail)
		{
			if (input == null) throw new UserFacingException("資料不完整");

			var subject = (input.Subject ?? "").Trim();
			if (subject.Length < TicketCodes.SubjectMinLength || subject.Length > TicketCodes.SubjectMaxLength)
				throw new UserFacingException($"主旨需為 {TicketCodes.SubjectMinLength}～{TicketCodes.SubjectMaxLength} 字");

			var message = (input.MessageText ?? "").Trim();
			if (message.Length < TicketCodes.MessageMinLength || message.Length > TicketCodes.MessageMaxLength)
				throw new UserFacingException($"問題描述需為 {TicketCodes.MessageMinLength}～{TicketCodes.MessageMaxLength} 字");

			// 會員未填 email 時用帳號的 email；訪客一定要填
			var email = string.IsNullOrWhiteSpace(input.Email) ? accountEmail : input.Email;
			var emailError = UserProfileRules.CheckEmail(email);
			if (emailError != null) throw new UserFacingException(emailError);

			if (input.CategoryId is not > 0 || !await _repo.IsActiveCategoryAsync(input.CategoryId.Value))
				throw new UserFacingException("請選擇問題分類");

			if (image != null && image.Length > 0)
				await CheckImageAsync(image);

			var ticketId = await _repo.CreateAsync(new TicketIn
			{
				UserId = userNumberId ?? 0,                // 會員編號只看登入身分，不採用表單的值
				CategoryId = input.CategoryId,
				Subject = subject,
				MessageText = message,
				Email = email!.Trim(),
				Priority = TicketCodes.PriorityNormal       // 前台沒有優先順序選項，一律「中」
			});

			// 工單先建立，附件失敗只記 log（避免附件上傳後工單沒建成留下孤兒檔案）
			if (image != null && image.Length > 0)
			{
				try
				{
					var fileId = await UploadImageAsync(image);
					if (fileId.HasValue)
						await _repo.UpdateImgIdAsync(ticketId, fileId.Value);
					else
						_logger.LogWarning("工單 {TicketId} 附件上傳沒有回傳檔案編號", ticketId);
				}
				catch (Exception ex)
				{
					_logger.LogError(ex, "工單 {TicketId} 附件上傳失敗", ticketId);
				}
			}

			return ticketId;
		}

		public async Task<TicketOut?> GetTicketForUserAsync(int ticketId, int userNumberId)
		{
			var ticket = await _repo.GetByIdAsync(ticketId);
			return ticket != null && ticket.UserId == userNumberId ? ticket : null;
		}

		public async Task<IEnumerable<TicketMessageDto>?> GetMessagesForUserAsync(int ticketId, int userNumberId)
		{
			var ticket = await _repo.GetByIdAsync(ticketId);
			if (ticket == null || ticket.UserId != userNumberId) return null;

			var messages = (await _repo.GetMessagesAsync(ticketId)).ToList();
			foreach (var m in messages)
			{
				// 客服回覆是 HTML（前台用 v-html 顯示），舊資料存檔時沒過濾，讀出時再過濾一次
				if (m.SenderType == TicketCodes.SenderStaff)
					m.MessageText = HtmlWhitelist.Sanitize(m.MessageText);
			}
			return messages;
		}

		public Task<IEnumerable<TicketsDto>> GetByUserIdAsync(int userNumberId)
			=> _repo.GetByUserIdAsync(userNumberId, TicketCodes.MyTicketsMax);

		private static async Task CheckImageAsync(IFormFile image)
		{
			if (image.Length > TicketCodes.MaxImageBytes)
				throw new UserFacingException("圖片大小不得超過 5MB");

			var ext = Path.GetExtension(image.FileName ?? "");
			if (!ImageExtensions.Contains(ext) || !(image.ContentType ?? "").StartsWith("image/", StringComparison.OrdinalIgnoreCase))
				throw new UserFacingException("附件只接受 JPG、PNG、GIF、WEBP 圖片");

			// 檢查檔頭，避免只改副檔名的檔案
			var head = new byte[12];
			await using var stream = image.OpenReadStream();
			var read = await stream.ReadAsync(head.AsMemory(0, head.Length));
			if (!LooksLikeImage(head, read))
				throw new UserFacingException("附件只接受 JPG、PNG、GIF、WEBP 圖片");
		}

		private static bool LooksLikeImage(byte[] h, int n)
		{
			if (n >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return true;                       // JPG
			if (n >= 8 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) return true;      // PNG
			if (n >= 6 && h[0] == 0x47 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x38) return true;      // GIF
			if (n >= 12 && h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46
				&& h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50) return true;            // WEBP
			return false;
		}

		private async Task<int?> UploadImageAsync(IFormFile image)
		{
			var uploadDto = new AssetFileUploadDto
			{
				ModuleId = "CS",
				ProgId = "Ticket",
				Meta = new List<AssetFileDetailsDto>
				{
					new AssetFileDetailsDto
					{
						File = image,
						AltText = "客服工單附件",
						Caption = "客戶上傳圖片"
					}
				}
			};

			var result = await _assetRepo.AddFilesAsync(uploadDto);
			var root = JsonSerializer.SerializeToElement((object)result);
			if (root.ValueKind != JsonValueKind.Object
				|| !root.TryGetProperty("data", out var data)
				|| data.ValueKind != JsonValueKind.Array
				|| data.GetArrayLength() == 0)
				return null;

			var first = data[0];
			return first.TryGetProperty("FileId", out var id) && id.TryGetInt32(out var fileId) ? fileId : null;
		}
	}
}
