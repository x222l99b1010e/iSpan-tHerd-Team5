namespace tHerdBackend.Services.USER
{
	public class SmtpSettings
	{
		public required string smtpMailAddress { get; set; }
		public required string smtpMailPassword { get; set; }
		public string smtpHost { get; set; } = "smtp.gmail.com";
		public int smtpPort { get; set; } = 587;

		public bool IsConfigured => !string.IsNullOrWhiteSpace(smtpHost)
			&& !string.IsNullOrWhiteSpace(smtpMailAddress) && !string.IsNullOrWhiteSpace(smtpMailPassword);
	}
}
