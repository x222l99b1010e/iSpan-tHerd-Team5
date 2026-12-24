using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.MKT
{
	/// <summary>領券的資格與數量，以及結帳時算出來的折扣</summary>
	[Collection(DatabaseCollection.Name)]
	public class CouponTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		#region 領券

		[Fact]
		public async Task 領到一張剩餘數量就少一張()
		{
			var member = await _data.MemberAsync();
			var coupon = await _data.CouponAsync();

			await ClaimAsync(member, coupon);

			Assert.Equal(9, await _data.LeftQtyAsync(coupon.CouponId));
			Assert.Equal(member, Assert.Single(await _data.WalletAsync(coupon.CouponId)).UserNumberId);
		}

		[Fact]
		public async Task 超過每人限領張數不能再領()
		{
			var member = await _data.MemberAsync();
			var coupon = await _data.CouponAsync(change: c => c.UserLimit = 2);
			await ClaimAsync(member, coupon);
			await ClaimAsync(member, coupon);

			await AssertCannotClaimAsync(member, coupon, "已經領過");

			Assert.Equal(8, await _data.LeftQtyAsync(coupon.CouponId));
		}

		[Fact]
		public async Task 沒有開放的優惠券不能領()
		{
			var member = await _data.MemberAsync();
			var now = TaiwanTime.Now;

			await AssertCannotClaimAsync(member, await _data.CouponAsync(change: c => c.IsActive = false), "停用");
			await AssertCannotClaimAsync(member, await _data.CouponAsync(change: c => c.StartDate = now.AddMinutes(5)), "還沒開放");
			await AssertCannotClaimAsync(member, await _data.CouponAsync(change: c => c.EndDate = now.AddMinutes(-5)), "過期");
			await AssertCannotClaimAsync(member, await _data.CouponAsync(change: c => c.LeftQty = 0), "領完");
		}

		[Theory]
		[InlineData("MR002", true)]
		[InlineData("MR003", true)]
		[InlineData("MR001", false)]
		[InlineData("MR004", false)]
		public async Task 限定等級的優惠券只給勾選的等級(string rank, bool canClaim)
		{
			var member = await _data.MemberAsync(m => m.MemberRankId = rank);
			var coupon = await RankCouponAsync("MR002", "MR003");

			await AssertClaimableAsync(member, coupon, canClaim);
		}

		[Fact]
		public async Task 不能領的會員看得到是哪些等級限定()
			=> await AssertCannotClaimAsync(await _data.MemberAsync(), await RankCouponAsync("MR003", "MR002"), "只給MR002、MR003");

		[Fact]
		public async Task 後台可以改優惠券限定的等級()
		{
			var coupon = await RankCouponAsync("MR002", "MR003");

			await SaveAsync(form => form.RankIds = ["MR003", "MR004"]);
			await AssertClaimableAsync(await _data.MemberAsync(m => m.MemberRankId = "MR002"), coupon, false);
			await AssertClaimableAsync(await _data.MemberAsync(m => m.MemberRankId = "MR004"), coupon, true);

			await SaveAsync(form => form.RankIds = []);
			await AssertClaimableAsync(await _data.MemberAsync(), coupon, true);

			async Task SaveAsync(Action<CouponEditDto> change)
			{
				await using var scope = database.NewScope();
				var form = (await scope.Get<ICouponAdminService>().GetFormAsync(coupon.CouponId))!;
				change(form);
				Assert.Empty((await scope.Get<ICouponAdminService>().SaveAsync(form, TestData.StaffId)).Errors);
			}
		}

		[Fact]
		public async Task 打開表單後等級被別人改過就不能存檔()
		{
			var coupon = await RankCouponAsync("MR002");
			await using var scope = database.NewScope();
			var (mine, theirs) = ((await scope.Get<ICouponAdminService>().GetFormAsync(coupon.CouponId))!, (await scope.Get<ICouponAdminService>().GetFormAsync(coupon.CouponId))!);
			theirs.RankIds = ["MR003"];
			await scope.Get<ICouponAdminService>().SaveAsync(theirs, TestData.StaffId);

			Assert.Equal(UserFacingException.ChangedByOthers, (await Assert.ThrowsAsync<UserFacingException>(() => scope.Get<ICouponAdminService>().SaveAsync(mine, TestData.StaffId))).Message);
		}

		[Fact]
		public async Task 生日券只限生日當月領取()
		{
			var today = TaiwanTime.Today;
			var coupon = await BirthdayCouponAsync();

			await AssertClaimableAsync(await _data.MemberAsync(m => m.BirthDate = new DateTime(1990, today.Month, 1)), coupon, true);
			await AssertClaimableAsync(await _data.MemberAsync(m => m.BirthDate = new DateTime(1990, today.AddMonths(1).Month, 1)), coupon, false);
			await AssertClaimableAsync(await _data.MemberAsync(), coupon, false);
		}

		[Fact]
		public async Task 生日券每年可以再領一張()
		{
			var member = await _data.MemberAsync(m => m.BirthDate = new DateTime(1990, TaiwanTime.Today.Month, 1));
			var coupon = await BirthdayCouponAsync();
			await _data.ClaimedAsync(member, coupon, TaiwanTime.Now.AddYears(-1));

			Assert.False(await IsReceivedAsync(member, coupon));
			await ClaimAsync(member, coupon);

			Assert.True(await IsReceivedAsync(member, coupon));
			await AssertCannotClaimAsync(member, coupon, "今年已經領過");
			Assert.Equal(2, (await _data.WalletAsync(coupon.CouponId)).Count(w => w.UserNumberId == member));
		}

		[Fact]
		public async Task 一般的券去年領過今年也不能再領()
		{
			var member = await _data.MemberAsync();
			var coupon = await _data.CouponAsync();
			await _data.ClaimedAsync(member, coupon, TaiwanTime.Now.AddYears(-1));

			Assert.True(await IsReceivedAsync(member, coupon));
			await AssertCannotClaimAsync(member, coupon, "已經領過");
		}

		[Fact]
		public async Task 新客優惠只給還沒買過的會員領()
		{
			var sku = await _data.StockedSkuAsync();
			var coupon = await _data.CouponAsync(change: c => c.CouponName = "新客優惠");
			var (newcomer, unpaid, cancelled) = (await _data.MemberAsync(), await _data.MemberAsync(), await _data.MemberAsync());
			await _data.OrderAsync(unpaid, (sku.SkuId, 1));
			await _data.OrderAsync(cancelled, (sku.SkuId, 1), change: o => o.OrderStatusId = OrderStatuses.Cancelled);

			await AssertClaimableAsync(newcomer, coupon, true);
			await AssertClaimableAsync(unpaid, coupon, false);
			await AssertClaimableAsync(cancelled, coupon, true);

			await _data.OrderAsync(newcomer, (sku.SkuId, 1));
			Assert.Single(await OffersAsync(newcomer, 1000));
		}

		[Fact]
		public async Task 推薦碼的優惠券只給填過有效推薦碼的會員()
		{
			var coupon = await _data.CouponAsync(change: c => c.CouponCode = "INV800");
			await _data.MemberAsync(m => m.ReferralCode = "FRIEND");

			await AssertClaimableAsync(await _data.MemberAsync(m => m.UsedReferralCode = "FRIEND"), coupon, true);
			await AssertClaimableAsync(await _data.MemberAsync(m => m.UsedReferralCode = "NOBODY"), coupon, false);
			await AssertClaimableAsync(await _data.MemberAsync(m => m.UsedReferralCode = m.ReferralCode = "MYSELF"), coupon, false);
			await AssertClaimableAsync(await _data.MemberAsync(), coupon, false);
		}

		[Fact]
		public async Task 遊戲優惠券只給今天玩到那個分數的會員()
		{
			const int score = 60;
			var coupon = await _data.CouponAsync(change: c => (c.CouponName, c.CouponCode) = ($"翻牌遊戲獎勵({score}分)", $"GAME{score}"));

			await AssertClaimableAsync(await PlayedAsync(score, daysAgo: 0), coupon, true);
			await AssertClaimableAsync(await PlayedAsync(score + 10, daysAgo: 0), coupon, false);
			await AssertClaimableAsync(await PlayedAsync(score, daysAgo: 1), coupon, false);
		}

		[Fact]
		public async Task 最後一張同時被領時只有一個人領到()
		{
			const int count = 6;
			var coupon = await _data.CouponAsync(change: c => c.LeftQty = 1);
			var members = new int[count];
			for (var i = 0; i < count; i++) members[i] = await _data.MemberAsync();

			var succeeded = await Concurrently.RunAsync(database, count, (scope, i) => scope.Get<IMktCouponService>().ClaimAsync(members[i], coupon.CouponId));

			Assert.Equal(1, succeeded);
			Assert.Equal(0, await _data.LeftQtyAsync(coupon.CouponId));
			Assert.Single(await _data.WalletAsync(coupon.CouponId));
		}

		[Fact]
		public async Task 同一位會員連按好幾下只領到一張()
		{
			var member = await _data.MemberAsync();
			var coupon = await _data.CouponAsync();

			var succeeded = await Concurrently.RunAsync(database, 5, (scope, _) => scope.Get<IMktCouponService>().ClaimAsync(member, coupon.CouponId));

			Assert.Equal(1, succeeded);
			Assert.Equal(9, await _data.LeftQtyAsync(coupon.CouponId));
		}

		#endregion

		#region 折扣

		[Theory]
		[InlineData(100, null, 1000, 100)]
		[InlineData(null, 10, 1005, 101)]
		[InlineData(null, 10, 1004, 100)]
		[InlineData(500, null, 300, 300)]
		public async Task 折扣金額(int? amount, int? percent, int subtotal, int expected)
		{
			var member = await _data.MemberAsync();
			await _data.OwnedCouponAsync(member, change: c => (c.DiscountAmount, c.DiscountPercent) = (amount, percent));

			Assert.Equal(expected, Assert.Single(await OffersAsync(member, subtotal)).DiscountAmount);
		}

		[Theory]
		[InlineData(799, 1)]
		[InlineData(800, 0)]
		public async Task 還差多少才到門檻(int subtotal, int gap)
		{
			var member = await _data.MemberAsync();
			await _data.OwnedCouponAsync(member, threshold: "800");

			Assert.Equal(gap, Assert.Single(await OffersAsync(member, subtotal)).Gap);
		}

		[Fact]
		public async Task 門檻設定錯誤的優惠券不會變成沒有門檻()
		{
			var member = await _data.MemberAsync();
			await _data.OwnedCouponAsync(member, threshold: "滿八百");

			Assert.Empty(await OffersAsync(member, 1000));
		}

		[Fact]
		public async Task 停用或過期的優惠券領到了也不能用()
		{
			var member = await _data.MemberAsync();
			await _data.OwnedCouponAsync(member, change: c => c.EndDate = TaiwanTime.Now.AddMinutes(1));
			Assert.Single(await OffersAsync(member, 1000));

			await using (var scope = database.NewScope())
			{
				var id = scope.Db.UserCouponWallets.Single(w => w.UserNumberId == member).CouponId;
				scope.Db.MktCoupons.Single(c => c.CouponId == id).EndDate = TaiwanTime.Now.AddMinutes(-1);
				await scope.Db.SaveChangesAsync();
			}

			Assert.Empty(await OffersAsync(member, 1000));
		}

		[Fact]
		public async Task 超過領取後的使用時數就不能用()
		{
			var member = await _data.MemberAsync();
			await _data.OwnedCouponAsync(member, change: c => c.ValidHours = 2);
			Assert.Single(await OffersAsync(member, 1000));

			await using (var scope = database.NewScope())
			{
				scope.Db.UserCouponWallets.Single(w => w.UserNumberId == member).ClaimedDate = TaiwanTime.Now.AddHours(-3);
				await scope.Db.SaveChangesAsync();
			}

			Assert.Empty(await OffersAsync(member, 1000));
		}

		#endregion

		private async Task<string> ClaimAsync(int member, MktCoupon coupon)
		{
			await using var scope = database.NewScope();
			return await scope.Get<IMktCouponService>().ClaimAsync(member, coupon.CouponId);
		}

		private async Task AssertCannotClaimAsync(int member, MktCoupon coupon, string reason)
			=> Assert.Contains(reason, (await Assert.ThrowsAsync<UserFacingException>(() => ClaimAsync(member, coupon))).Message);

		/// <summary>可以領的清單和實際領取的結果要一致</summary>
		private async Task AssertClaimableAsync(int member, MktCoupon coupon, bool canClaim)
		{
			await using (var scope = database.NewScope())
			{
				var listed = await scope.Get<IMktCouponService>().GetClaimableAsync(member);
				Assert.Equal(canClaim, listed.Exists(c => c.CouponId == coupon.CouponId));
			}
			if (canClaim) await ClaimAsync(member, coupon);
			else await Assert.ThrowsAsync<UserFacingException>(() => ClaimAsync(member, coupon));
		}

		/// <summary>優惠券名稱不能重複，生日券整個測試只有一張</summary>
		private async Task<MktCoupon> BirthdayCouponAsync()
		{
			const string name = "會員生日禮優惠";
			await using var scope = database.NewScope();
			return scope.Db.MktCoupons.SingleOrDefault(c => c.CouponName == name) ?? await _data.CouponAsync(change: c => (c.CouponName, c.IsYearly) = (name, true));
		}

		private async Task<MktCoupon> RankCouponAsync(params string[] ranks)
		{
			var coupon = await _data.CouponAsync();
			await using var scope = database.NewScope();
			var saved = scope.Db.MktCoupons.Single(c => c.CouponId == coupon.CouponId);
			foreach (var rank in scope.Db.UserMemberRanks.Where(r => ranks.Contains(r.MemberRankId))) saved.MemberRanks.Add(rank);
			await scope.Db.SaveChangesAsync();
			return coupon;
		}

		private async Task<bool> IsReceivedAsync(int member, MktCoupon coupon)
		{
			await using var scope = database.NewScope();
			return (await scope.Get<IMktCouponService>().GetClaimableAsync(member)).Single(c => c.CouponId == coupon.CouponId).IsReceived;
		}

		private async Task<int> PlayedAsync(int score, int daysAgo)
		{
			var member = await _data.MemberAsync();
			await using var scope = database.NewScope();
			scope.Db.MktGameRecords.Add(new MktGameRecord
			{
				UserNumberId = member,
				Score = score,
				PlayedDate = DateOnly.FromDateTime(TaiwanTime.Today.AddDays(-daysAgo)),
				CreatedDate = TaiwanTime.Now
			});
			await scope.Db.SaveChangesAsync();
			return member;
		}

		private async Task<List<CouponOfferDto>> OffersAsync(int member, decimal subtotal)
		{
			await using var scope = database.NewScope();
			return await scope.Get<IMktPromotionService>().GetOffersAsync(member, subtotal);
		}
	}
}
