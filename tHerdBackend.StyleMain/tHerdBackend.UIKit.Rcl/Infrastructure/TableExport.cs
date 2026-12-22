using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using iText.IO.Font;
using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using iText.Layout.Properties;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.UIKit.Rcl.Infrastructure
{
	/// <summary>
	/// 匯出檔的一欄。Value 回傳 DateOnly 只印日期、DateTime 印到分。
	/// PdfWidth 是 PDF 欄寬的比例，填 0 代表紙張寬度有限、這一欄只放在 Excel 和 CSV
	/// </summary>
	public sealed record ExportColumn<T>(string Title, Func<T, object?> Value, float PdfWidth = 1);

	/// <summary>把清單匯出成 Excel、CSV 或 PDF，欄位順序相同</summary>
	public static class TableExport
	{
		private const string DateFormat = "yyyy/MM/dd";
		private const string DateTimeFormat = "yyyy/MM/dd HH:mm";
		private const int PdfFlushRows = 50;

		/// <param name="format">xlsx、csv、pdf</param>
		/// <param name="name">檔名（後面會加上今天日期）與 PDF 的標題</param>
		public static IActionResult Export<T>(this ControllerBase controller, string? format, string name,
			IReadOnlyCollection<T> rows, params ExportColumn<T>[] columns)
		{
			var fileName = $"{name}_{TaiwanTime.Today:yyyyMMdd}.{format}";
			return format switch
			{
				"xlsx" => controller.File(ToExcel(name, rows, columns), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName),
				"csv" => controller.File(ToCsv(rows, columns), "text/csv; charset=utf-8", fileName),
				"pdf" => controller.File(ToPdf(controller, name, rows, columns), "application/pdf", fileName),
				_ => throw new UserFacingException("只能匯出 Excel、CSV 或 PDF")
			};
		}

		private static byte[] ToExcel<T>(string name, IEnumerable<T> rows, ExportColumn<T>[] columns)
		{
			using var workbook = new XLWorkbook();
			var sheet = workbook.Worksheets.Add(name);
			for (var i = 0; i < columns.Length; i++) sheet.Cell(1, i + 1).Value = columns[i].Title;
			sheet.Row(1).Style.Font.Bold = true;
			sheet.SheetView.FreezeRows(1);

			var line = 1;
			foreach (var row in rows)
			{
				line++;
				for (var i = 0; i < columns.Length; i++)
				{
					var cell = sheet.Cell(line, i + 1);
					switch (columns[i].Value(row))
					{
						case DateOnly date:
							cell.Value = date.ToDateTime(TimeOnly.MinValue);
							cell.Style.DateFormat.Format = DateFormat;
							break;
						case DateTime time:
							cell.Value = time;
							cell.Style.DateFormat.Format = DateTimeFormat;
							break;
						case { } value:
							cell.Value = XLCellValue.FromObject(value, CultureInfo.InvariantCulture);
							break;
					}
				}
			}
			sheet.Columns().AdjustToContents(1, Math.Min(line, 200), 8, 60);

			using var stream = new MemoryStream();
			workbook.SaveAs(stream);
			return stream.ToArray();
		}

		private static byte[] ToCsv<T>(IEnumerable<T> rows, ExportColumn<T>[] columns)
		{
			var csv = new StringBuilder().AppendJoin(',', columns.Select(c => Escape(c.Title))).Append("\r\n");
			foreach (var row in rows)
				csv.AppendJoin(',', columns.Select(c => c.Value(row) is string text ? Escape(text) : Text(c.Value(row)))).Append("\r\n");

			// 開頭加 BOM，Excel 開啟才不會亂碼
			var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
			return [.. utf8.GetPreamble(), .. utf8.GetBytes(csv.ToString())];
		}

		/// <summary>文字開頭是 = + - @ 時 Excel 會當公式執行，前面加單引號讓它只當文字</summary>
		private static string Escape(string text)
		{
			if (text.Length > 0 && "=+-@\t\r".Contains(text[0])) text = "'" + text;
			return text.IndexOfAny([',', '"', '\r', '\n']) < 0 ? text : $"\"{text.Replace("\"", "\"\"")}\"";
		}

		private static byte[] ToPdf<T>(ControllerBase controller, string name, IReadOnlyCollection<T> rows, ExportColumn<T>[] columns)
		{
			using var stream = new MemoryStream();
			using (var document = new Document(new PdfDocument(new PdfWriter(stream)), PageSize.A4.Rotate()))
			{
				document.SetMargins(24, 24, 24, 24);
				document.SetFont(ChineseFont(controller)).SetFontSize(8);
				document.Add(new Paragraph(name).SetFontSize(14));
				document.Add(new Paragraph($"共 {rows.Count:N0} 筆，{TaiwanTime.Now:yyyy/MM/dd HH:mm} 匯出"));

				// 欄寬固定、每幾十列就寫出去：整張表排完再輸出的話，兩千列要將近一分鐘
				var printed = columns.Where(c => c.PdfWidth > 0).ToArray();
				var table = new Table(UnitValue.CreatePercentArray(printed.Select(c => c.PdfWidth).ToArray()), largeTable: true);
				table.UseAllAvailableWidth().SetFixedLayout();
				foreach (var column in printed)
					table.AddHeaderCell(new Cell().Add(new Paragraph(column.Title)).SetBackgroundColor(new DeviceRgb(232, 243, 245)));
				document.Add(table);

				var count = 0;
				foreach (var row in rows)
				{
					foreach (var column in printed) table.AddCell(new Cell().Add(new Paragraph(Text(column.Value(row)))));
					if (++count % PdfFlushRows == 0) table.Flush();
				}
				table.Complete();
			}
			return stream.ToArray();
		}

		private static PdfFont ChineseFont(ControllerBase controller)
		{
			var folder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
			foreach (var file in new[] { "msjh.ttc", "mingliu.ttc", "kaiu.ttf" })
			{
				var path = System.IO.Path.Combine(folder, file);
				if (!File.Exists(path)) continue;
				return PdfFontFactory.CreateFont(file.EndsWith(".ttc") ? path + ",0" : path,
					PdfEncodings.IDENTITY_H, PdfFontFactory.EmbeddingStrategy.PREFER_EMBEDDED);
			}

			// 沒有中文字型時印出來會是空白，寧可不給檔案
			controller.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
				.CreateLogger(typeof(TableExport)).LogError("匯出 PDF 失敗：主機的字型資料夾 {Folder} 沒有中文字型", folder);
			throw new UserFacingException("主機沒有中文字型，無法產生 PDF，請改用 Excel 或 CSV");
		}

		private static string Text(object? value) => value switch
		{
			null => "",
			DateOnly date => date.ToString(DateFormat, CultureInfo.InvariantCulture),
			DateTime time => time.ToString(DateTimeFormat, CultureInfo.InvariantCulture),
			IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
			_ => value.ToString() ?? ""
		};
	}
}
