using Microsoft.Extensions.Caching.Memory;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.CS;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.CS
{
	/// <summary>用一句話找常見問題：口語字不影響結果</summary>
	[Collection(DatabaseCollection.Name)]
	public class FaqSearchTests(TestDatabase database)
	{
		private const string Shipping = "宅配要幾天會到？";
		private const string CouponFails = "優惠券無法使用怎麼辦？";
		private const string CouponUse = "如何領取優惠券？";

		[Theory]
		[InlineData("宅配", Shipping)]
		[InlineData("我想知道宅配", Shipping)]
		[InlineData("請問一下可不可以宅配呢", Shipping)]
		[InlineData("優惠券無法使用", CouponFails)]
		[InlineData("為什麼不能用優惠券", CouponFails)]
		[InlineData("怎麼領優惠券", CouponUse)]
		public async Task 口語的問法也找得到(string question, string expected)
		{
			await using var scope = database.NewScope();
			await using var transaction = await scope.Db.Database.BeginTransactionAsync();
			var category = new CsFaqCategory { CategoryName = "測試分類", IsActive = true, CreatedDate = TaiwanTime.Now };
			category.CsFaqs.Add(NewFaq(Shipping, "出貨後二到三天送達。", "宅配"));
			category.CsFaqs.Add(NewFaq(CouponUse, "在優惠券專區按領取，結帳時選擇要使用的優惠券。", "領取優惠券"));
			category.CsFaqs.Add(NewFaq(CouponFails, "請確認門檻與期限。", "優惠券無法使用", "不能用優惠券"));
			var order = 1;
			foreach (var faq in category.CsFaqs) faq.OrderSeq = order++;
			scope.Db.CsFaqCategories.Add(category);
			await scope.Db.SaveChangesAsync();
			using var cache = new MemoryCache(new MemoryCacheOptions());

			var found = await new FaqService(scope.Db, cache).SearchAsync(question, 5);

			Assert.Equal(expected, found.FirstOrDefault()?.Title);
		}

		[Theory]
		[InlineData("宅配的客服時間", 1, true)]
		[InlineData("我要找客服人員", 0, true)]
		[InlineData("宅配", 1, false)]
		public async Task 提到客服還是先找常見問題(string message, int atLeast, bool showContact)
		{
			await using var scope = database.NewScope();
			await using var transaction = await scope.Db.Database.BeginTransactionAsync();
			var category = new CsFaqCategory { CategoryName = "測試分類", IsActive = true, CreatedDate = TaiwanTime.Now };
			category.CsFaqs.Add(NewFaq(Shipping, "出貨後二到三天送達。", "宅配"));
			scope.Db.CsFaqCategories.Add(category);
			await scope.Db.SaveChangesAsync();
			using var cache = new MemoryCache(new MemoryCacheOptions());

			var reply = await new FaqService(scope.Db, cache).AskAsync(message);

			Assert.Equal(atLeast, reply.Faqs.Count);
			Assert.Equal(showContact, reply.ShowContact);
		}

		[Fact]
		public async Task 停用的圖片不出現在常見問題裡()
		{
			var data = new TestData(database);
			var (shown, disabled) = (await data.ImageAsync("常見問題"), await data.ImageAsync("常見問題", f => f.IsActive = false));
			await using var scope = database.NewScope();
			await using var transaction = await scope.Db.Database.BeginTransactionAsync();
			var category = new CsFaqCategory { CategoryName = "測試分類", IsActive = true, CreatedDate = TaiwanTime.Now };
			category.CsFaqs.Add(NewFaq(Shipping, $"看圖<img src=\"{shown.FileUrl}\"><img src=\"{disabled.FileUrl}\">", "宅配"));
			scope.Db.CsFaqCategories.Add(category);
			await scope.Db.SaveChangesAsync();
			using var cache = new MemoryCache(new MemoryCacheOptions());

			var found = Assert.Single(await new FaqService(scope.Db, cache).SearchAsync("宅配", 5));

			Assert.Contains(shown.FileUrl!, found.AnswerHtml);
			Assert.DoesNotContain(disabled.FileUrl!, found.AnswerHtml);
		}

		private static CsFaq NewFaq(string title, string answer, params string[] keywords) => new()
		{
			Title = title,
			AnswerHtml = $"<p>{answer}</p>",
			IsActive = true,
			CreatedDate = TaiwanTime.Now,
			CsFaqKeywords = [.. keywords.Select(k => new CsFaqKeyword { Keyword = k, CreatedDate = TaiwanTime.Now })]
		};
	}
}
