using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.CS;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.CS
{
	/// <summary>會員的客服紀錄：只看得到自己的</summary>
	[Collection(DatabaseCollection.Name)]
	public class TicketTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 別人的客服紀錄看不到也不能補充()
		{
			var (owner, other) = (await _data.MemberAsync(), await _data.MemberAsync());
			var id = await TicketAsync(owner);
			await using var scope = database.NewScope();
			var tickets = scope.Get<TicketService>();

			Assert.NotNull(await tickets.FindMineAsync(id, owner));
			Assert.Null(await tickets.FindMineAsync(id, other));
			Assert.Empty((await tickets.GetMineAsync(other, 1)).Items);
			await Assert.ThrowsAsync<UserFacingException>(() => tickets.FollowUpAsync(id, other, "別人的補充"));
			Assert.False(await scope.Db.CsTicketMessages.AnyAsync(m => m.TicketId == id && m.MessageText == "別人的補充"));
		}

		[Fact]
		public async Task 補充說明後回到待處理()
		{
			var member = await _data.MemberAsync();
			var id = await TicketAsync(member, TicketCodes.StatusReplied);
			await using var scope = database.NewScope();

			await scope.Get<TicketService>().FollowUpAsync(id, member, "補充說明");

			Assert.Equal(TicketCodes.StatusPending, await scope.Db.CsTickets.Where(t => t.TicketId == id).Select(t => t.Status).SingleAsync());
		}

		[Fact]
		public async Task 結案的紀錄不能再補充()
		{
			var member = await _data.MemberAsync();
			var id = await TicketAsync(member, TicketCodes.StatusClosed);
			await using var scope = database.NewScope();

			await Assert.ThrowsAsync<UserFacingException>(() => scope.Get<TicketService>().FollowUpAsync(id, member, "補充說明"));
		}

		private async Task<int> TicketAsync(int member, int status = TicketCodes.StatusPending)
		{
			await using var scope = database.NewScope();
			var ticket = new CsTicket
			{
				UserId = member,
				Subject = "測試工單",
				Email = "member@example.com",
				Status = status,
				CreatedDate = TaiwanTime.Now,
				CsTicketMessages = [new() { SenderType = TicketCodes.SenderCustomer, MessageText = "測試內容", CreatedDate = TaiwanTime.Now }]
			};
			scope.Db.CsTickets.Add(ticket);
			await scope.Db.SaveChangesAsync();
			return ticket.TicketId;
		}
	}
}
