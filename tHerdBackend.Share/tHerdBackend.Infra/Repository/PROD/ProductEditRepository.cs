using Dapper;
using Microsoft.Data.SqlClient;
using System.Data;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;

namespace tHerdBackend.Infra.Repository.PROD
{
	/// <summary>
	/// 後台商品編輯頁的讀寫。
	/// 存檔只處理表單上看得到的資料：沒有出現在表單上的 SKU 與沒有對到 SKU 的規格值一律保留，不會因為存檔而消失。
	/// </summary>
	public class ProductEditRepository : IProductEditRepository
	{
		private const string TypeLabelSql = @"
			SELECT c.ProductTypeId, c.ProductTypeName, p.ProductTypeName AS ParentName
			  FROM PROD_ProductTypeConfig c
			  LEFT JOIN PROD_ProductTypeConfig p ON p.ProductTypeId = c.ParentId ";

		private readonly ISqlConnectionFactory _factory;
		private readonly ICurrentUser _currentUser;

		public ProductEditRepository(ISqlConnectionFactory factory, ICurrentUser currentUser)
		{
			_factory = factory;
			_currentUser = currentUser;
		}

		#region 讀取

		public async Task<ProductEditDto?> GetAsync(int productId, CancellationToken ct = default)
		{
			using var conn = Open();

			var form = await conn.QueryFirstOrDefaultAsync<ProductEditDto>(new CommandDefinition(@"
				SELECT ProductId, BrandId, ProductName, ShortDesc, FullDesc, IsPublished,
				       Weight, VolumeCubicMeter, VolumeUnit
				  FROM PROD_Product WHERE ProductId = @ProductId;",
				new { ProductId = productId }, cancellationToken: ct));
			if (form == null) return null;

			using (var multi = await conn.QueryMultipleAsync(new CommandDefinition(@"
				SELECT ProductTypeId, IsPrimary FROM PROD_ProductType
				 WHERE ProductId = @ProductId ORDER BY IsPrimary DESC, ProductTypeId;

				SELECT SpecificationConfigId, GroupName FROM PROD_SpecificationConfig
				 WHERE ProductId = @ProductId ORDER BY OrderSeq, SpecificationConfigId;

				SELECT SkuId, SpecCode, Barcode, CostPrice, ListPrice, UnitPrice, SalePrice,
				       SafetyStockQty, ReorderPoint, MaxStockQty, ShelfLifeDays, StartDate, EndDate, IsActive
				  FROM PROD_ProductSku WHERE ProductId = @ProductId ORDER BY SkuId;

				SELECT ImgId FROM PROD_ProductImage
				 WHERE ProductId = @ProductId AND ImgId IS NOT NULL ORDER BY IsMain DESC, OrderSeq, ImageId;",
				new { ProductId = productId }, cancellationToken: ct)))
			{
				form.Types = (await multi.ReadAsync<ProductEditTypeDto>()).ToList();
				form.SpecGroups = (await multi.ReadAsync<ProductEditSpecGroupDto>()).ToList();
				form.Skus = (await multi.ReadAsync<ProductEditSkuDto>()).ToList();
				form.ImageIds = (await multi.ReadAsync<int>()).Distinct().ToList();
			}

			var values = (await LoadSpecValuesAsync(conn, null, productId, ct)).ToDictionary(v => (v.SkuId, v.ConfigId), v => v.OptionName);
			foreach (var sku in form.Skus)
			{
				sku.SpecValues = form.SpecGroups
					.Select(g => values.GetValueOrDefault((sku.SkuId, g.SpecificationConfigId)))
					.ToList();
			}

			await FillDisplayAsync(conn, form, ct);
			form.Version = VersionOf(form.CreatedDate, form.RevisedDate);
			return form;
		}

		public async Task FillDisplayAsync(ProductEditDto form, CancellationToken ct = default)
		{
			using var conn = Open();
			await FillDisplayAsync(conn, form, ct);
		}

		private static async Task FillDisplayAsync(IDbConnection conn, ProductEditDto form, CancellationToken ct)
		{
			if (form.ProductId > 0)
			{
				var info = await conn.QueryFirstOrDefaultAsync<ProductEditDto>(new CommandDefinition(@"
					SELECT p.ProductCode, p.CreatedDate, p.RevisedDate,
					       CONCAT(c.LastName, c.FirstName) AS CreatorName, CONCAT(r.LastName, r.FirstName) AS ReviserName
					  FROM PROD_Product p
					  LEFT JOIN AspNetUsers c ON c.UserNumberId = p.Creator
					  LEFT JOIN AspNetUsers r ON r.UserNumberId = p.Reviser
					 WHERE p.ProductId = @ProductId;",
					new { form.ProductId }, cancellationToken: ct));
				if (info != null)
				{
					form.ProductCode = info.ProductCode;
					form.CreatorName = info.CreatorName;
					form.CreatedDate = info.CreatedDate;
					form.ReviserName = info.ReviserName;
					form.RevisedDate = info.RevisedDate;
				}

				var saved = (await conn.QueryAsync<ProductEditSkuDto>(new CommandDefinition(
					"SELECT SkuId, SkuCode, StockQty FROM PROD_ProductSku WHERE ProductId = @ProductId;",
					new { form.ProductId }, cancellationToken: ct))).ToDictionary(s => s.SkuId);
				foreach (var sku in form.Skus)
				{
					if (!saved.TryGetValue(sku.SkuId, out var s)) continue;
					sku.SkuCode = s.SkuCode;
					sku.StockQty = s.StockQty;
				}
			}

			if (form.Types.Count > 0)
			{
				var labels = (await conn.QueryAsync<ProductTypeOptionDto>(new CommandDefinition(
					TypeLabelSql + " WHERE c.ProductTypeId IN @Ids;",
					new { Ids = form.Types.Select(t => t.ProductTypeId) }, cancellationToken: ct)))
					.ToDictionary(t => t.ProductTypeId, t => t.Label);
				foreach (var type in form.Types)
					type.Label = labels.GetValueOrDefault(type.ProductTypeId);
			}

			if (form.ImageIds.Count > 0)
			{
				var files = (await conn.QueryAsync<ProductImageDto>(new CommandDefinition(@"
					SELECT FileId AS ImgId, FileUrl, AltText, MimeType, IsActive
					  FROM SYS_AssetFile WHERE FileId IN @Ids;",
					new { Ids = form.ImageIds }, cancellationToken: ct))).ToDictionary(f => f.ImgId);
				form.Images = form.ImageIds.Where(files.ContainsKey).Select(id => files[id]).ToList();
			}
		}

		public async Task<ProductOptionsDto> GetOptionsAsync(CancellationToken ct = default)
		{
			using var conn = Open();
			using var multi = await conn.QueryMultipleAsync(new CommandDefinition($@"
				SELECT b.BrandId, b.BrandName, b.BrandCode, b.SupplierId, s.SupplierName
				  FROM SUP_Brand b
				  LEFT JOIN SUP_Supplier s ON s.SupplierId = b.SupplierId
				 ORDER BY b.BrandName;

				{TypeLabelSql}
				 WHERE c.IsActive = 1
				 ORDER BY c.ProductTypeName, c.ProductTypeId;", cancellationToken: ct));

			return new ProductOptionsDto
			{
				Brands = (await multi.ReadAsync<LoadBrandOptionDto>()).ToList(),
				Types = (await multi.ReadAsync<ProductTypeOptionDto>()).ToList()
			};
		}

		public async Task<bool> NameExistsAsync(string productName, int excludeProductId, CancellationToken ct = default)
		{
			using var conn = Open();
			return await conn.ExecuteScalarAsync<bool>(new CommandDefinition(@"
				SELECT CAST(CASE WHEN EXISTS (SELECT 1 FROM PROD_Product
				                               WHERE ProductName = @Name AND ProductId <> @ExcludeId) THEN 1 ELSE 0 END AS bit);",
				new { Name = productName, ExcludeId = excludeProductId }, cancellationToken: ct));
		}

		public async Task<List<string>> GetUsedBarcodesAsync(IReadOnlyCollection<string> barcodes, int excludeProductId, CancellationToken ct = default)
		{
			if (barcodes.Count == 0) return new();

			using var conn = Open();
			return (await conn.QueryAsync<string>(new CommandDefinition(
				"SELECT Barcode FROM PROD_ProductSku WHERE Barcode IN @Barcodes AND ProductId <> @ExcludeId;",
				new { Barcodes = barcodes, ExcludeId = excludeProductId }, cancellationToken: ct))).ToList();
		}

		#endregion

		#region 存檔

		public async Task<int> SaveAsync(ProductEditDto form, CancellationToken ct = default)
		{
			using var conn = Open();
			using var tran = conn.BeginTransaction();
			try
			{
				var productId = form.ProductId > 0
					? await UpdateProductAsync(conn, tran, form)
					: await InsertProductAsync(conn, tran, form);

				await SaveTypesAsync(conn, tran, productId, form.Types);
				var skuIds = await SaveSkusAsync(conn, tran, productId, form.Skus);
				await SaveSpecsAsync(conn, tran, productId, form, skuIds);
				await SaveImagesAsync(conn, tran, productId, form.ImageIds);

				tran.Commit();
				return productId;
			}
			catch (SqlException ex) when (DescribeConflict(ex) is { } message)
			{
				throw new UserFacingException(message);
			}
		}

		private async Task<int> InsertProductAsync(IDbConnection conn, IDbTransaction tran, ProductEditDto form)
		{
			var productId = await conn.ExecuteScalarAsync<int>(@"
				INSERT INTO PROD_Product
				    (BrandId, ProductCode, ProductName, ShortDesc, FullDesc, IsPublished,
				     Weight, VolumeCubicMeter, VolumeUnit, Creator, CreatedDate, Reviser, RevisedDate)
				OUTPUT INSERTED.ProductId
				VALUES
				    (@BrandId, '', @ProductName, @ShortDesc, @FullDesc, @IsPublished,
				     @Weight, @VolumeCubicMeter, @VolumeUnit, @UserId, @Now, @UserId, @Now);",
				ProductParams(form), tran);

			await conn.ExecuteAsync("UPDATE PROD_Product SET ProductCode = @Code WHERE ProductId = @ProductId;",
				new { Code = $"P{productId:D4}", ProductId = productId }, tran);
			return productId;
		}

		private async Task<int> UpdateProductAsync(IDbConnection conn, IDbTransaction tran, ProductEditDto form)
		{
			// 先鎖 SKU 再鎖商品，和結帳、入庫同一個順序
			var skuIds = await conn.QueryAsync<int>("SELECT SkuId FROM PROD_ProductSku WHERE ProductId = @ProductId;", new { form.ProductId }, tran);
			var locked = new DynamicParameters();
			locked.Add(SkuLock.Parameter, SkuLock.ValueOf(skuIds));
			await conn.ExecuteAsync(SkuLock.Sql, locked, tran);

			// 鎖住商品再比對版本，兩個人同時存檔時後面那位會看到前一位的結果
			var saved = await conn.QueryFirstOrDefaultAsync<ProductEditDto>(
				"SELECT CreatedDate, RevisedDate FROM PROD_Product WITH (UPDLOCK, HOLDLOCK) WHERE ProductId = @ProductId;",
				new { form.ProductId }, tran)
				?? throw new UserFacingException("找不到這個商品，可能已被刪除");

			if (VersionOf(saved.CreatedDate, saved.RevisedDate) != form.Version)
				throw new UserFacingException("這個商品剛被別人改過，為避免蓋掉對方的修改，這次沒有存檔。請先記下您改的內容，重新開啟商品後再修改");

			await conn.ExecuteAsync(@"
				UPDATE PROD_Product
				   SET BrandId = @BrandId, ProductName = @ProductName, ShortDesc = @ShortDesc, FullDesc = @FullDesc,
				       IsPublished = @IsPublished, Weight = @Weight, VolumeCubicMeter = @VolumeCubicMeter,
				       VolumeUnit = @VolumeUnit, Reviser = @UserId, RevisedDate = @Now
				 WHERE ProductId = @ProductId;", ProductParams(form), tran);
			return form.ProductId;
		}

		private object ProductParams(ProductEditDto form) => new
		{
			form.ProductId,
			form.BrandId,
			ProductName = form.ProductName!.Trim(),
			form.ShortDesc,
			form.FullDesc,
			form.IsPublished,
			form.Weight,
			form.VolumeCubicMeter,
			form.VolumeUnit,
			UserId = _currentUser.UserNumberId,
			Now = TaiwanTime.Now
		};

		private static async Task SaveTypesAsync(IDbConnection conn, IDbTransaction tran, int productId, List<ProductEditTypeDto> types)
		{
			await conn.ExecuteAsync("DELETE FROM PROD_ProductType WHERE ProductId = @ProductId;", new { ProductId = productId }, tran);
			await conn.ExecuteAsync(
				"INSERT INTO PROD_ProductType (ProductTypeId, ProductId, IsPrimary) VALUES (@ProductTypeId, @ProductId, @IsPrimary);",
				types.Select(t => new { t.ProductTypeId, ProductId = productId, t.IsPrimary }), tran);
		}

		/// <summary>回傳每張 SKU 卡的編號，順序與表單相同</summary>
		private static async Task<int[]> SaveSkusAsync(IDbConnection conn, IDbTransaction tran, int productId, List<ProductEditSkuDto> skus)
		{
			var savedBarcodes = (await conn.QueryAsync<(int SkuId, string? Barcode)>(
				"SELECT SkuId, Barcode FROM PROD_ProductSku WHERE ProductId = @ProductId;",
				new { ProductId = productId }, tran)).ToDictionary(s => s.SkuId, s => s.Barcode);

			var existing = skus.Where(s => s.SkuId > 0).ToList();
			if (existing.Any(s => !savedBarcodes.ContainsKey(s.SkuId)) || existing.GroupBy(s => s.SkuId).Any(g => g.Count() > 1))
				throw new UserFacingException("SKU 的編號有誤，請重新開啟商品後再修改");

			// 條碼有唯一索引：先清掉有改的，兩個 SKU 互換條碼時才不會在中途撞在一起
			var changed = existing.Where(s => savedBarcodes[s.SkuId] is { } old && old != Clean(s.Barcode)).Select(s => s.SkuId).ToList();
			if (changed.Count > 0)
				await conn.ExecuteAsync("UPDATE PROD_ProductSku SET Barcode = NULL WHERE SkuId IN @Ids;", new { Ids = changed }, tran);

			var skuCodePrefix = await GetSkuCodePrefixAsync(conn, tran, productId);
			var skuIds = new int[skus.Count];
			for (var i = 0; i < skus.Count; i++)
			{
				var sku = skus[i];
				skuIds[i] = sku.SkuId > 0 ? sku.SkuId : await InsertSkuAsync(conn, tran, productId, sku);

				// 庫存只由進出貨異動，這裡不寫；日期沒變時保留資料庫裡原本的時間
				await conn.ExecuteAsync(@"
					UPDATE PROD_ProductSku
					   SET SpecCode = @SpecCode, SkuCode = @SkuCode, Barcode = @Barcode,
					       CostPrice = @CostPrice, ListPrice = @ListPrice, UnitPrice = @UnitPrice, SalePrice = @SalePrice,
					       SafetyStockQty = @SafetyStockQty, ReorderPoint = @ReorderPoint, MaxStockQty = @MaxStockQty,
					       ShelfLifeDays = @ShelfLifeDays, IsActive = @IsActive,
					       StartDate = CASE WHEN CAST(StartDate AS date) = CAST(@StartDate AS date) THEN StartDate ELSE @StartDate END,
					       EndDate = CASE WHEN CAST(EndDate AS date) = CAST(@EndDate AS date) THEN EndDate ELSE @EndDate END
					 WHERE SkuId = @SkuId AND ProductId = @ProductId;",
					SkuParams(productId, skuIds[i], $"{skuCodePrefix}-{skuIds[i]:D4}-{sku.SpecCode!.Trim()}", sku), tran);
			}

			// 主要 SKU 空白、不是這個商品的或已停用時，改成第一個啟用的（前台清單的價格用它）
			await conn.ExecuteAsync(@"
				UPDATE p
				   SET MainSkuId = (SELECT TOP 1 s.SkuId FROM PROD_ProductSku s
				                     WHERE s.ProductId = p.ProductId ORDER BY s.IsActive DESC, s.SkuId)
				  FROM PROD_Product p
				 WHERE p.ProductId = @ProductId
				   AND NOT EXISTS (SELECT 1 FROM PROD_ProductSku s
				                    WHERE s.SkuId = p.MainSkuId AND s.ProductId = p.ProductId AND s.IsActive = 1);",
				new { ProductId = productId }, tran);

			return skuIds;
		}

		private static Task<int> InsertSkuAsync(IDbConnection conn, IDbTransaction tran, int productId, ProductEditSkuDto sku)
			=> conn.ExecuteScalarAsync<int>(@"
				INSERT INTO PROD_ProductSku
				    (ProductId, SpecCode, SkuCode, CostPrice, ListPrice, UnitPrice, SalePrice, StockQty,
				     SafetyStockQty, ReorderPoint, MaxStockQty, IsAllowBackorder, ShelfLifeDays, StartDate, EndDate, IsActive)
				OUTPUT INSERTED.SkuId
				VALUES
				    (@ProductId, @SpecCode, @SkuCode, @CostPrice, @ListPrice, @UnitPrice, @SalePrice, 0,
				     @SafetyStockQty, @ReorderPoint, @MaxStockQty, 0, @ShelfLifeDays, @StartDate, @EndDate, @IsActive);",
				// SKU 代碼含編號，要先存進去才知道；這裡先放不會重複的暫時值
				SkuParams(productId, 0, "TEMP-" + Guid.NewGuid().ToString("N"), sku), tran);

		private static object SkuParams(int productId, int skuId, string skuCode, ProductEditSkuDto sku) => new
		{
			ProductId = productId,
			SkuId = skuId,
			SkuCode = skuCode,
			SpecCode = sku.SpecCode!.Trim(),
			Barcode = Clean(sku.Barcode),
			sku.CostPrice,
			sku.ListPrice,
			sku.UnitPrice,
			SalePrice = sku.SalePrice > 0 ? sku.SalePrice : null,
			sku.SafetyStockQty,
			sku.ReorderPoint,
			sku.MaxStockQty,
			sku.ShelfLifeDays,
			StartDate = sku.StartDate!.Value.Date,
			EndDate = sku.EndDate?.Date,
			sku.IsActive
		};

		/// <summary>SKU 代碼前半段：品牌簡碼-主分類代碼-商品簡碼</summary>
		private static Task<string> GetSkuCodePrefixAsync(IDbConnection conn, IDbTransaction tran, int productId)
			=> conn.QuerySingleAsync<string>(@"
				SELECT CONCAT(ISNULL(b.BrandCode, 'BR'), '-', ISNULL(t.ProductTypeCode, 'PT'), '-', p.ProductCode)
				  FROM PROD_Product p
				  LEFT JOIN SUP_Brand b ON b.BrandId = p.BrandId
				  OUTER APPLY (SELECT TOP 1 c.ProductTypeCode
				                 FROM PROD_ProductType pt
				                 JOIN PROD_ProductTypeConfig c ON c.ProductTypeId = pt.ProductTypeId
				                WHERE pt.ProductId = p.ProductId AND pt.IsPrimary = 1) t
				 WHERE p.ProductId = @ProductId;", new { ProductId = productId }, tran);

		/// <summary>
		/// 規格分類與規格值。每個 SKU 在每個分類有自己的一筆規格值（前台用規格值反查 SKU，不能共用）。
		/// 只刪除使用者在畫面上移除的分類，與被清空的規格值。
		/// </summary>
		private static async Task SaveSpecsAsync(IDbConnection conn, IDbTransaction tran, int productId, ProductEditDto form, int[] skuIds)
		{
			var ownGroupIds = (await conn.QueryAsync<int>(
				"SELECT SpecificationConfigId FROM PROD_SpecificationConfig WHERE ProductId = @ProductId;",
				new { ProductId = productId }, tran)).ToHashSet();

			var groupIds = new int[form.SpecGroups.Count];
			for (var j = 0; j < groupIds.Length; j++)
			{
				var group = form.SpecGroups[j];
				var args = new { ProductId = productId, GroupName = group.GroupName!.Trim(), OrderSeq = j, Id = group.SpecificationConfigId };

				if (group.SpecificationConfigId > 0)
				{
					if (!ownGroupIds.Remove(group.SpecificationConfigId))
						throw new UserFacingException("規格分類的編號有誤，請重新開啟商品後再修改");

					groupIds[j] = group.SpecificationConfigId;
					await conn.ExecuteAsync(
						"UPDATE PROD_SpecificationConfig SET GroupName = @GroupName, OrderSeq = @OrderSeq WHERE SpecificationConfigId = @Id;",
						args, tran);
				}
				else
				{
					groupIds[j] = await conn.ExecuteScalarAsync<int>(@"
						INSERT INTO PROD_SpecificationConfig (ProductId, GroupName, OrderSeq)
						OUTPUT INSERTED.SpecificationConfigId VALUES (@ProductId, @GroupName, @OrderSeq);", args, tran);
				}
			}

			// 沒有被上面認領的就是使用者移除的分類
			if (ownGroupIds.Count > 0)
			{
				await conn.ExecuteAsync(@"
					DELETE v FROM PROD_SkuSpecificationValue v
					  JOIN PROD_SpecificationOption o ON o.SpecificationOptionId = v.SpecificationOptionId
					 WHERE o.SpecificationConfigId IN @Ids;
					DELETE FROM PROD_SpecificationOption WHERE SpecificationConfigId IN @Ids;
					DELETE FROM PROD_SpecificationConfig WHERE SpecificationConfigId IN @Ids;",
					new { Ids = ownGroupIds }, tran);
			}

			var saved = (await LoadSpecValuesAsync(conn, tran, productId, default)).ToDictionary(v => (v.SkuId, v.ConfigId));
			for (var i = 0; i < skuIds.Length; i++)
			{
				for (var j = 0; j < groupIds.Length; j++)
				{
					var value = Clean(form.Skus[i].SpecValues.ElementAtOrDefault(j));
					saved.TryGetValue((skuIds[i], groupIds[j]), out var old);
					if (value == old.OptionName) continue;

					var args = new { old.OptionId, Value = value, ConfigId = groupIds[j], SkuId = skuIds[i], OrderSeq = i };
					await conn.ExecuteAsync((value, old.OptionId) switch
					{
						(null, _) => @"
							DELETE FROM PROD_SkuSpecificationValue WHERE SpecificationOptionId = @OptionId;
							DELETE FROM PROD_SpecificationOption WHERE SpecificationOptionId = @OptionId;",
						(_, > 0) => "UPDATE PROD_SpecificationOption SET OptionName = @Value WHERE SpecificationOptionId = @OptionId;",
						_ => @"
							INSERT INTO PROD_SpecificationOption (SpecificationConfigId, OptionName, OrderSeq) VALUES (@ConfigId, @Value, @OrderSeq);
							INSERT INTO PROD_SkuSpecificationValue (SkuId, SpecificationOptionId) VALUES (@SkuId, CAST(SCOPE_IDENTITY() AS int));"
					}, args, tran);
				}
			}
		}

		/// <summary>每個 SKU 在每個規格分類的值；同一分類有多筆時取最早的一筆</summary>
		private static Task<IEnumerable<(int SkuId, int ConfigId, int OptionId, string OptionName)>> LoadSpecValuesAsync(
			IDbConnection conn, IDbTransaction? tran, int productId, CancellationToken ct)
			=> conn.QueryAsync<(int, int, int, string)>(new CommandDefinition(@"
				SELECT SkuId, SpecificationConfigId, SpecificationOptionId, OptionName
				  FROM (SELECT v.SkuId, o.SpecificationConfigId, o.SpecificationOptionId, o.OptionName,
				               ROW_NUMBER() OVER (PARTITION BY v.SkuId, o.SpecificationConfigId ORDER BY o.SpecificationOptionId) AS RowNo
				          FROM PROD_SkuSpecificationValue v
				          JOIN PROD_SpecificationOption o ON o.SpecificationOptionId = v.SpecificationOptionId
				          JOIN PROD_SpecificationConfig c ON c.SpecificationConfigId = o.SpecificationConfigId
				         WHERE c.ProductId = @ProductId) x
				 WHERE RowNo = 1;", new { ProductId = productId }, tran, cancellationToken: ct));

		private static async Task SaveImagesAsync(IDbConnection conn, IDbTransaction tran, int productId, List<int> imageIds)
		{
			var ids = imageIds.Distinct().ToList();
			await conn.ExecuteAsync(@"
				DELETE FROM PROD_ProductImage WHERE ProductId = @ProductId AND (ImgId IS NULL OR ImgId NOT IN @Ids);
				-- 每個商品只能有一張主圖（唯一索引），先全部取消再設定
				UPDATE PROD_ProductImage SET IsMain = 0 WHERE ProductId = @ProductId AND IsMain = 1;",
				new { ProductId = productId, Ids = ids }, tran);

			await conn.ExecuteAsync(@"
				UPDATE PROD_ProductImage SET IsMain = @IsMain, OrderSeq = @OrderSeq WHERE ProductId = @ProductId AND ImgId = @ImgId;
				IF @@ROWCOUNT = 0
				    INSERT INTO PROD_ProductImage (ProductId, ImgId, IsMain, OrderSeq) VALUES (@ProductId, @ImgId, @IsMain, @OrderSeq);",
				ids.Select((id, i) => new { ProductId = productId, ImgId = id, IsMain = i == 0, OrderSeq = i + 1 }), tran);
		}

		#endregion

		private IDbConnection Open()
		{
			var conn = _factory.Create();
			if (conn.State != ConnectionState.Open) conn.Open();
			return conn;
		}

		private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

		private static string VersionOf(DateTime createdDate, DateTime? revisedDate)
			=> (revisedDate ?? createdDate).ToString("yyyy-MM-ddTHH:mm:ss.fffffff");

		/// <summary>檢查之後、寫入之前剛好被別人搶先時，由唯一索引或外鍵擋下；其他資料庫錯誤照常往外丟</summary>
		private static string? DescribeConflict(SqlException ex) => ex.Number switch
		{
			2601 or 2627 when ex.Message.Contains("ProductName") => "商品名稱已經有其他商品使用",
			2601 or 2627 when ex.Message.Contains("Barcode") => "條碼已經有其他 SKU 使用",
			2601 or 2627 => "資料和現有的商品重複，請檢查後再存檔",
			1205 => "剛好有人在購買這個商品或調整庫存，這次沒有存檔，請再按一次儲存",
			547 => "品牌、分類或圖片剛被刪除，請重新選擇後再存檔",
			_ => null
		};
	}
}
