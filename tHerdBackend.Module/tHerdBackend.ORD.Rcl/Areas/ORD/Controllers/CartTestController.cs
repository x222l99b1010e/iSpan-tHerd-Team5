using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Hosting;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.ORD.Rcl.Areas.ORD.Controllers
{
	/// <summary>
	/// 購物車測試：會建立真的訂單並扣庫存，所以只在開發環境開放，其他環境一律 404
	/// </summary>
	[Area("ORD")]
	public class CartTestController : Controller
	{
		private readonly ITestOrderService _testOrders;
		private readonly ICurrentUser _me;
		private readonly IWebHostEnvironment _env;

		public CartTestController(ITestOrderService testOrders, ICurrentUser me, IWebHostEnvironment env)
		{
			_testOrders = testOrders;
			_me = me;
			_env = env;
		}

		public override void OnActionExecuting(ActionExecutingContext context)
		{
			if (!_env.IsDevelopment()) context.Result = NotFound();
		}

		[HttpGet]
		public IActionResult Index() => View();

		[HttpGet]
		public async Task<IActionResult> SampleCart(CancellationToken ct) => Json(await _testOrders.GetSampleCartAsync(ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Checkout(List<TestCheckoutItemDto> items, CancellationToken ct)
			=> ModelState.IsValid ? Json(await _testOrders.CreateAsync(items, _me.UserNumberId, ct)) : this.InvalidForm();
	}
}
