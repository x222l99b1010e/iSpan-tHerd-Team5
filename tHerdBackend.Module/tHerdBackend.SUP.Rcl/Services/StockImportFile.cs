using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.AspNetCore.Http;
using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.SUP.Rcl.Services
{
	/// <summary>讀取庫存匯入檔（.xlsx、.csv）。欄位順序不拘，依第一列的欄名對應</summary>
	public static class StockImportFile
	{
		public const int MaxRows = 500;
		public const int MaxMegabytes = 2;

		/// <summary>範本檔裡的範例列用這兩個字辨認，匯入時略過</summary>
		public const string ExampleMark = "範例";

		private const string DateFormat = "yyyy/MM/dd";
		private static readonly string[] DateFormats = ["yyyy/M/d", "yyyy-M-d", "yyyy.M.d", "yyyyMMdd"];

		public static async Task<List<StockImportRowDto>> ReadAsync(IFormFile? file, CancellationToken ct)
		{
			if (file == null || file.Length == 0) throw new UserFacingException("請選擇要匯入的檔案");
			if (file.Length > MaxMegabytes * 1024 * 1024) throw new UserFacingException($"檔案不能超過 {MaxMegabytes} MB");

			using var stream = new MemoryStream();
			await file.CopyToAsync(stream, ct);
			var lines = Path.GetExtension(file.FileName).ToLowerInvariant() switch
			{
				".xlsx" => ReadExcel(stream),
				".csv" => ReadCsv(stream.ToArray()),
				_ => throw new UserFacingException("只能匯入 .xlsx 或 .csv 檔")
			};
			return ToRows(lines);
		}

		private static List<(int Number, string[] Cells)> ReadExcel(Stream stream)
		{
			try
			{
				using var workbook = new XLWorkbook(stream);
				return workbook.Worksheets.First().RowsUsed()
					.Take(MaxRows + 3)
					.Select(row => (row.RowNumber(), row.Cells(1, row.LastCellUsed()?.Address.ColumnNumber ?? 1).Select(CellText).ToArray()))
					.ToList();
			}
			catch (Exception ex) when (ex is not OutOfMemoryException)
			{
				throw new UserFacingException("這個 Excel 檔讀不出來，請確認檔案沒有損壞，也沒有設密碼");
			}
		}

		private static string CellText(IXLCell cell) => cell.Value switch
		{
			{ IsDateTime: true } value => value.GetDateTime().ToString(DateFormat, CultureInfo.InvariantCulture),
			{ IsNumber: true } value => value.GetNumber().ToString(CultureInfo.InvariantCulture),
			var value => value.ToString(CultureInfo.InvariantCulture).Trim()
		};

		private static List<(int Number, string[] Cells)> ReadCsv(byte[] bytes)
		{
			using var parser = new CsvParser(new StringReader(Decode(bytes)), new CsvConfiguration(CultureInfo.InvariantCulture)
			{
				BadDataFound = null,
				TrimOptions = TrimOptions.Trim
			});
			var lines = new List<(int, string[])>();
			while (lines.Count < MaxRows + 3 && parser.Read()) lines.Add((parser.RawRow, parser.Record!));
			return lines;
		}

		/// <summary>Excel 另存的 CSV 可能是 UTF-8 或 Big5</summary>
		private static string Decode(byte[] bytes)
		{
			try
			{
				return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('\uFEFF');
			}
			catch (DecoderFallbackException)
			{
				return CodePagesEncodingProvider.Instance.GetEncoding(950)!.GetString(bytes);
			}
		}

		private static List<StockImportRowDto> ToRows(List<(int Number, string[] Cells)> lines)
		{
			lines.RemoveAll(line => line.Cells.All(string.IsNullOrWhiteSpace));
			if (lines.Count == 0) throw new UserFacingException("檔案裡沒有資料");

			var header = lines[0].Cells.Select(title => title.Replace(" ", "").ToUpperInvariant()).ToArray();
			int Column(params string[] names) => Array.FindIndex(header, title => names.Any(title.StartsWith));
			var sku = Column("SKU");
			var qty = Column("數量");
			var manufacture = Column("製造日期");
			var expire = Column("到期日");
			var remark = Column("備註");
			if (sku < 0 || qty < 0) throw new UserFacingException("第一列要有「SKU」和「數量」這兩個欄名，請下載範本對照");

			var rows = lines.Skip(1).Where(line => !line.Cells.Any(cell => cell.Contains(ExampleMark))).ToList();
			if (rows.Count == 0) throw new UserFacingException("檔案裡除了範例，沒有要匯入的資料");
			if (rows.Count > MaxRows) throw new UserFacingException($"一次最多匯入 {MaxRows} 列，請分成幾個檔案");

			return rows.Select(line =>
			{
				string Cell(int column) => column >= 0 && column < line.Cells.Length ? line.Cells[column].Trim() : "";
				return ToRow(line.Number, Cell(sku), Cell(qty), Cell(manufacture), Cell(expire), Cell(remark));
			}).ToList();
		}

		private static StockImportRowDto ToRow(int number, string sku, string qty, string manufacture, string expire, string remark)
		{
			var problems = new List<string>();
			if (sku.Length == 0) problems.Add("沒有填 SKU");
			if (!int.TryParse(qty, NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var count) || count is < 1 or > StockChangeFormDto.MaxQty)
				problems.Add("數量要填 1 以上的整數");
			var manufactureDate = Date(manufacture, "製造日期", problems);
			var expireDate = Date(expire, "到期日", problems);
			if (manufactureDate > TaiwanTime.Today) problems.Add("製造日期不能晚於今天");
			if (expireDate <= manufactureDate) problems.Add("到期日要晚於製造日期");
			if (remark.Length > StockChangeFormDto.MaxRemarkLength) problems.Add($"備註最多 {StockChangeFormDto.MaxRemarkLength} 字");

			return new StockImportRowDto
			{
				Row = number,
				SkuCode = sku,
				Qty = count,
				ManufactureDate = manufactureDate,
				ExpireDate = expireDate,
				Remark = remark,
				Error = problems.Count == 0 ? null : string.Join("、", problems)
			};
		}

		private static DateTime? Date(string text, string name, List<string> problems)
		{
			if (text.Length == 0) return null;
			if (DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
			problems.Add($"{name}「{text}」不是日期，請用 2026/12/31 這種格式");
			return null;
		}
	}
}
