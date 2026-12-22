using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using System.Text;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Interfaces.CS;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
	/// <summary>儀表板匯出：數字與畫面上的四張卡片相同</summary>
	[ApiController]
	[Area("CS")]
	[Route("api/cs/export")]
	[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
	public class ExportController : ControllerBase
	{
		private readonly IDashboardService _service;

		public ExportController(IDashboardService service)
		{
			_service = service;
		}

		[HttpGet("kpi")]
		public async Task<IActionResult> ExportKpi(int days = 30)
		{
			var (start, end, kpi) = await _service.GetKpiAsync(days);

			using var workbook = new XLWorkbook();
			var sheet = workbook.Worksheets.Add("KPI 總表");
			sheet.Cell(1, 1).Value = "指標";
			sheet.Cell(1, 2).Value = "數值";
			sheet.Range("A1:B1").Style.Font.Bold = true;
			var row = 2;
			foreach (var (name, value) in Rows(kpi))
			{
				sheet.Cell(row, 1).Value = name;
				sheet.Cell(row++, 2).Value = value;
			}
			sheet.Columns().AdjustToContents();

			using var stream = new MemoryStream();
			workbook.SaveAs(stream);
			return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
				FileName(start, end, "xlsx"));
		}

		[HttpGet("kpi.csv")]
		public async Task<IActionResult> ExportKpiCsv(int days = 30)
		{
			var (start, end, kpi) = await _service.GetKpiAsync(days);

			var csv = new StringBuilder("指標,數值\r\n");
			foreach (var (name, value) in Rows(kpi))
				csv.Append(name).Append(',').Append(value.ToString("0.##")).Append("\r\n");

			// 開頭加 BOM，Excel 開啟才不會亂碼
			var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
			return File([.. utf8.GetPreamble(), .. utf8.GetBytes(csv.ToString())], "text/csv; charset=utf-8",
				FileName(start, end, "csv"));
		}

		private static IEnumerable<(string Name, decimal Value)> Rows(DashboardKpiDto kpi) =>
		[
			("營收", kpi.Revenue),
			("訂單數", kpi.Orders),
			("售出數量", kpi.Units),
			("平均客單價", kpi.AverageOrder)
		];

		private static string FileName(DateTime start, DateTime end, string extension) =>
			$"kpi_{start:yyyyMMdd}-{end:yyyyMMdd}.{extension}";
	}
}
