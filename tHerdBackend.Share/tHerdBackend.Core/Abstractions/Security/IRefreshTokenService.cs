namespace tHerdBackend.Core.Abstractions.Security
{
	/// <summary>前台登入的續期憑證。資料庫只存雜湊，明文只在發出的那一次拿得到</summary>
	public interface IRefreshTokenService
	{
		Task<string> IssueAsync(string userId, string jwtId, TimeSpan lifetime);

		/// <summary>檢查憑證還能不能用；不能用時丟 SecurityTokenException</summary>
		Task<RefreshTokenInfo> ValidateAsync(string refreshTokenPlain);

		/// <summary>換一張新的，舊的作廢；不能換時丟 SecurityTokenException</summary>
		Task<string> RotateAsync(RefreshTokenInfo current, string newJwtId, TimeSpan lifetime);

		/// <summary>登出這個瀏覽器：這一張和之後換出來的都作廢。別的分頁可能剛好在續期</summary>
		Task SignOutAsync(string refreshTokenPlain);

		/// <summary>這個帳號的所有裝置都要重新登入</summary>
		Task RevokeAllForUserAsync(string userId, string reason = "revoked");
	}
}
