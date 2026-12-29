namespace tHerdBackend.Core.Abstractions
{
	public interface ICurrentUser
	{
		string Id { get; }
		int UserNumberId { get; }
		string? Email { get; }
		string? FullName { get; }
	}
}
