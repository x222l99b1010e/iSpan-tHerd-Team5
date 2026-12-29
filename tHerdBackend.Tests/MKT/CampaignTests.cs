using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.MKT
{
	/// <summary>停用活動時，底下的優惠券要不要一起停</summary>
	[Collection(DatabaseCollection.Name)]
	public class CampaignTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 停用活動預設不會動底下的優惠券()
		{
			var member = await _data.MemberAsync();
			var coupon = await _data.CouponAsync();
			await SiblingAsync(coupon, c => c.IsActive = false);
			await SiblingAsync(coupon, c => c.EndDate = TaiwanTime.Now.AddHours(-1));

			var (message, _) = await SaveAsync(coupon.CampaignId, form => form.IsActive = false);

			Assert.Contains("還有 1 張優惠券是啟用的", message);
			await ClaimAsync(member, coupon.CouponId);
			Assert.Single(await OffersAsync(member));
		}

		[Fact]
		public async Task 勾了一起停用就不能領也不能用()
		{
			var member = await _data.MemberAsync();
			var coupon = await _data.OwnedCouponAsync(member);
			var sibling = await SiblingAsync(coupon);
			var ended = await SiblingAsync(coupon, c => c.EndDate = TaiwanTime.Now.AddHours(-1));
			var other = await _data.OwnedCouponAsync(member);

			var (message, _) = await SaveAsync(coupon.CampaignId, form => (form.IsActive, form.StopCoupons) = (false, true));

			Assert.EndsWith("底下 2 張優惠券也停用了", message);
			Assert.Equal((false, "pInactive"), await StateAsync(coupon));
			Assert.Equal((false, "pInactive"), await StateAsync(sibling));
			Assert.Equal((true, "pActive"), await StateAsync(ended));
			Assert.Contains("停用", (await Assert.ThrowsAsync<UserFacingException>(() => ClaimAsync(member, sibling.CouponId))).Message);
			Assert.Equal(other.CouponId, Assert.Single(await OffersAsync(member)).CouponId);
		}

		[Fact]
		public async Task 已經停用的活動可以再把優惠券停掉()
		{
			var coupon = await _data.CouponAsync();
			await SaveAsync(coupon.CampaignId, form => form.IsActive = false);

			await SaveAsync(coupon.CampaignId, form => form.StopCoupons = true);

			Assert.Equal((false, "pInactive"), await StateAsync(coupon));
		}

		[Fact]
		public async Task 活動還啟用時不會停優惠券()
		{
			var coupon = await _data.CouponAsync();

			await SaveAsync(coupon.CampaignId, form => form.StopCoupons = true);

			Assert.Equal((true, "pActive"), await StateAsync(coupon));
		}

		[Fact]
		public async Task 一起停用時可以同時提早結束活動()
		{
			var coupon = await _data.CouponAsync(change: c => c.EndDate = TaiwanTime.Now.AddDays(10));
			void EndToday(CampaignEditDto form) => (form.IsActive, form.EndDate) = (false, TaiwanTime.Today);

			var (_, errors) = await SaveAsync(coupon.CampaignId, EndToday);
			Assert.Equal(nameof(CampaignEditDto.EndDate), Assert.Single(errors).Field);
			Assert.Equal((true, "pActive"), await StateAsync(coupon));

			(_, errors) = await SaveAsync(coupon.CampaignId, form =>
			{
				EndToday(form);
				form.StopCoupons = true;
			});
			Assert.Empty(errors);
			Assert.Equal((false, "pInactive"), await StateAsync(coupon));
		}

		[Fact]
		public async Task 表單列出會一起停用的優惠券與已經領走的張數()
		{
			var coupon = await _data.OwnedCouponAsync(await _data.MemberAsync());
			await _data.ClaimedAsync(await _data.MemberAsync(), coupon, TaiwanTime.Now);
			var sibling = await SiblingAsync(coupon, c => c.StartDate = TaiwanTime.Now.AddHours(1));
			await SiblingAsync(coupon, c => c.IsActive = false);
			await SiblingAsync(coupon, c => c.EndDate = TaiwanTime.Now.AddHours(-1));

			await using var scope = database.NewScope();
			var form = (await scope.Get<ICampaignAdminService>().GetFormAsync(coupon.CampaignId))!;

			Assert.Equal([coupon.CouponName, sibling.CouponName], form.OpenCoupons);
			Assert.Equal(2, form.UsableClaimedQty);
			Assert.Equal(4, form.CouponCount);
		}

		[Fact]
		public async Task 打開表單時不等正在寫入的領券紀錄()
		{
			var coupon = await _data.OwnedCouponAsync(await _data.MemberAsync());
			var claiming = await _data.MemberAsync();
			await _data.ClaimedAsync(claiming, coupon, TaiwanTime.Now);
			await using var writing = await Concurrently.LockAsync(database, $"UPDATE USER_CouponWallet SET ClaimedDate = DATEADD(second, 1, ClaimedDate) WHERE UserNumberId = {claiming}");

			await using var scope = database.NewScope();
			var form = await scope.Get<ICampaignAdminService>().GetFormAsync(coupon.CampaignId).WaitAsync(TimeSpan.FromSeconds(10));

			Assert.Equal(1, form!.UsableClaimedQty);
		}

		[Fact]
		public async Task 會員正在領券時停用活動不會互相卡住()
		{
			const int rounds = 10;
			for (var round = 0; round < rounds; round++)
			{
				var coupon = await _data.CouponAsync();
				var members = new[] { await _data.MemberAsync(), await _data.MemberAsync(), await _data.MemberAsync() };

				await Concurrently.RunAsync(database, members.Length + 1, (scope, i) => i == members.Length
					? SaveAsync(coupon.CampaignId, form => (form.IsActive, form.StopCoupons) = (false, true))
					: scope.Get<IMktCouponService>().ClaimAsync(members[i], coupon.CouponId));

				Assert.Equal((false, "pInactive"), await StateAsync(coupon));
				Assert.Equal(10 - (await _data.WalletAsync(coupon.CouponId)).Count, await _data.LeftQtyAsync(coupon.CouponId));
			}
		}

		/// <summary>同一個活動底下再加一張</summary>
		private Task<MktCoupon> SiblingAsync(MktCoupon coupon, Action<MktCoupon>? change = null)
			=> _data.CouponAsync(change: c =>
			{
				c.Campaign = null!;
				c.CampaignId = coupon.CampaignId;
				change?.Invoke(c);
			});

		/// <summary>後台打開活動的表單，改完存檔</summary>
		private async Task<(string Message, List<FieldError> Errors)> SaveAsync(int campaignId, Action<CampaignEditDto> change)
		{
			await using var scope = database.NewScope();
			var form = (await scope.Get<ICampaignAdminService>().GetFormAsync(campaignId))!;
			change(form);
			return await scope.Get<ICampaignAdminService>().SaveAsync(form, TestData.StaffId);
		}

		private async Task ClaimAsync(int member, int couponId)
		{
			await using var scope = database.NewScope();
			await scope.Get<IMktCouponService>().ClaimAsync(member, couponId);
		}

		private async Task<List<CouponOfferDto>> OffersAsync(int member)
		{
			await using var scope = database.NewScope();
			return await scope.Get<IMktPromotionService>().GetOffersAsync(member, 1000);
		}

		private async Task<(bool IsActive, string Status)> StateAsync(MktCoupon coupon)
		{
			await using var scope = database.NewScope();
			var saved = await scope.Db.MktCoupons.AsNoTracking().SingleAsync(c => c.CouponId == coupon.CouponId);
			return (saved.IsActive, saved.Status);
		}
	}
}
