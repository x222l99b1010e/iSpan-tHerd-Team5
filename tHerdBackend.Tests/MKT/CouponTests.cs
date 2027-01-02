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

			await EditAsync(coupon, form => form.RankIds = ["MR003", "MR004"]);
			await AssertClaimableAsync(await _data.MemberAsync(m => m.MemberRankId = "MR002"), coupon, false);
			await AssertClaimableAsync(await _data.MemberAsync(m => m.MemberRankId = "MR004"), coupon, true);

			await EditAsync(coupon, form => form.RankIds = []);
			await AssertClaimableAsync(await _data.MemberAsync(), coupon, true);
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
		public async Task 打開使用門檻後被別人改過就不能存檔()
		{
			var coupon = await _data.CouponAsync("500");
			await using var scope = database.NewScope();
			var coupons = scope.Get<ICouponAdminService>();
			var (mine, theirs) = ((await coupons.GetRuleFormAsync(coupon.RuleId))!, (await coupons.GetRuleFormAsync(coupon.RuleId))!);
			theirs.Threshold = 600;
			await coupons.SaveRuleAsync(theirs, TestData.StaffId);

			mine.Threshold = 700;
			await Assert.ThrowsAsync<UserFacingException>(() => coupons.SaveRuleAsync(mine, TestData.StaffId));
			Assert.Equal(600, (await coupons.GetRuleFormAsync(coupon.RuleId))!.Threshold);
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
		public async Task 遊戲玩過午夜時獎勵在玩完那一天可以領()
		{
			const int score = 70;
			var coupon = await _data.CouponAsync(change: c => (c.CouponName, c.CouponCode) = ($"翻牌遊戲獎勵({score}分)", $"GAME{score}"));

			await AssertClaimableAsync(await PlayedAsync(score, daysAgo: 1, finished: TaiwanTime.Today.AddSeconds(10)), coupon, true);
			await AssertClaimableAsync(await PlayedAsync(score, daysAgo: 1, finished: TaiwanTime.Today.AddSeconds(-10)), coupon, false);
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

		[Theory]
		[InlineData(1, true)]
		[InlineData(2, false)]
		public async Task 被領完的優惠券只列給領到上限的會員(int limit, bool isListed)
		{
			var (member, other) = (await _data.MemberAsync(), await _data.MemberAsync());
			var coupon = await _data.CouponAsync(change: c => (c.LeftQty, c.UserLimit) = (1, limit));
			await ClaimAsync(member, coupon);

			await using var scope = database.NewScope();
			var coupons = scope.Get<IMktCouponService>();
			Assert.Equal(isListed, (await coupons.GetClaimableAsync(member)).Exists(c => c.CouponId == coupon.CouponId && c.IsReceived));
			Assert.DoesNotContain(await coupons.GetClaimableAsync(member), c => c.CouponId == coupon.CouponId && !c.IsReceived);
			Assert.DoesNotContain(await coupons.GetClaimableAsync(other), c => c.CouponId == coupon.CouponId);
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
		public async Task 門檻設定錯誤的優惠券不列出來也不能領()
		{
			var (member, coupon) = (await _data.MemberAsync(), await _data.CouponAsync(threshold: "滿八百"));

			await AssertClaimableAsync(member, coupon, false);
			await AssertCannotClaimAsync(member, coupon, "設定有誤");
		}

		[Fact]
		public async Task 沒有記下門檻的券不會變成沒有門檻()
		{
			var member = await _data.MemberAsync();
			await _data.OwnedCouponAsync(member);
			await using (var scope = database.NewScope())
			{
				scope.Db.UserCouponWallets.Single(w => w.UserNumberId == member).Threshold = null;
				await scope.Db.SaveChangesAsync();
			}

			Assert.Empty(await OffersAsync(member, 1000));
		}

		[Fact]
		public async Task 後台改折扣與門檻只影響之後領的人()
		{
			var (before, after) = (await _data.MemberAsync(), await _data.MemberAsync());
			var coupon = await _data.CouponAsync(threshold: "500");
			await ClaimAsync(before, coupon);

			await EditAsync(coupon, form => (form.DiscountType, form.Discount) = (CouponEditDto.ByPercent, 5));
			await EditThresholdAsync(coupon, 800);
			await ClaimAsync(after, coupon);

			await AssertTermsAsync(before, amount: 100, percent: null, threshold: 500, discount: 100);
			await AssertTermsAsync(after, amount: null, percent: 5, threshold: 800, discount: 50);

			async Task AssertTermsAsync(int member, int? amount, int? percent, int threshold, int discount)
			{
				var offer = Assert.Single(await OffersAsync(member, 1000));
				Assert.Equal((threshold, discount), (offer.Threshold, offer.DiscountAmount));

				await using var scope = database.NewScope();
				var owned = Assert.Single((await scope.Get<IMktCouponService>().GetWalletAsync(member, null, 1)).Items);
				Assert.Equal((amount, percent, threshold), (owned.DiscountAmount, owned.DiscountPercent, owned.Threshold));
			}
		}

		[Theory]
		[InlineData(200, 50, 100)]
		[InlineData(500, 50, 0)]
		[InlineData(1000, 100, 0)]
		public async Task 同一種券有兩張而且條件不同時用這次最划算的(int subtotal, int discount, int gap)
		{
			var member = await _data.MemberAsync();
			var coupon = await _data.CouponAsync(threshold: "1000", change: c => c.UserLimit = 2);
			await ClaimAsync(member, coupon);
			await EditAsync(coupon, form => form.Discount = 50);
			await EditThresholdAsync(coupon, 300);
			await ClaimAsync(member, coupon);

			var offer = Assert.Single(await OffersAsync(member, subtotal));
			Assert.Equal((discount, gap), (offer.DiscountAmount, offer.Gap));
		}

		[Fact]
		public async Task 同一種券有兩張而且一樣划算時先用最早領的()
		{
			var member = await _data.MemberAsync();
			var coupon = await _data.CouponAsync(change: c => c.UserLimit = 2);
			await _data.ClaimedAsync(member, coupon, TaiwanTime.Now);
			await _data.ClaimedAsync(member, coupon, TaiwanTime.Now.AddHours(-1));

			var earliest = (await _data.WalletAsync(coupon.CouponId)).MinBy(w => w.ClaimedDate)!;
			Assert.Equal(earliest.CouponWalletId, Assert.Single(await OffersAsync(member, 1000)).CouponWalletId);
		}

		[Fact]
		public async Task 券夾分得出停用和過期()
		{
			Assert.Equal((WalletStates.Expired, true), await StateAsync(c => c.IsActive = false));
			Assert.Equal((WalletStates.Expired, false), await StateAsync(c => (c.IsActive, c.EndDate) = (false, TaiwanTime.Now.AddMinutes(-1))));

			// 開始日被往後改：到開始日時還在期限內的列在尚未開始，否則算過期
			Assert.Equal((WalletStates.Upcoming, false), await StateAsync(c => (c.StartDate, c.EndDate) = (TaiwanTime.Now.AddDays(1), TaiwanTime.Now.AddDays(2))));
			Assert.Equal((WalletStates.Expired, false), await StateAsync(c => (c.StartDate, c.EndDate, c.ValidHours) = (TaiwanTime.Now.AddDays(1), TaiwanTime.Now.AddDays(2), 1)));

			async Task<(string, bool)> StateAsync(Action<MktCoupon> change)
			{
				var member = await _data.MemberAsync();
				var coupon = await _data.OwnedCouponAsync(member);
				await using var scope = database.NewScope();
				change(scope.Db.MktCoupons.Single(c => c.CouponId == coupon.CouponId));
				await scope.Db.SaveChangesAsync();
				var owned = Assert.Single((await scope.Get<IMktCouponService>().GetWalletAsync(member, null, 1)).Items);
				return (owned.State, owned.IsDisabled);
			}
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

		/// <summary>後台打開優惠券的表單，改完存檔</summary>
		private async Task EditAsync(MktCoupon coupon, Action<CouponEditDto> change)
		{
			await using var scope = database.NewScope();
			var form = (await scope.Get<ICouponAdminService>().GetFormAsync(coupon.CouponId))!;
			change(form);
			Assert.Empty((await scope.Get<ICouponAdminService>().SaveAsync(form, TestData.StaffId)).Errors);
		}

		/// <summary>後台改這張券用的使用門檻</summary>
		private async Task EditThresholdAsync(MktCoupon coupon, int threshold)
		{
			await using var scope = database.NewScope();
			var form = (await scope.Get<ICouponAdminService>().GetRuleFormAsync(coupon.RuleId))!;
			form.Threshold = threshold;
			await scope.Get<ICouponAdminService>().SaveRuleAsync(form, TestData.StaffId);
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

		private async Task<int> PlayedAsync(int score, int daysAgo, DateTime? finished = null)
		{
			var member = await _data.MemberAsync();
			await using var scope = database.NewScope();
			scope.Db.MktGameRecords.Add(new MktGameRecord
			{
				UserNumberId = member,
				Score = score,
				PlayedDate = DateOnly.FromDateTime(TaiwanTime.Today.AddDays(-daysAgo)),
				CreatedDate = finished ?? TaiwanTime.Today.AddDays(-daysAgo)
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
