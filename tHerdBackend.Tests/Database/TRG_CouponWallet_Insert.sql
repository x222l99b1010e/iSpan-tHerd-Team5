-- 領券的觸發程序：領到一張就把優惠券的剩餘數量扣 1，不能領的整筆退回。內容和正式資料庫的相同，改了正式的這裡也要改
CREATE OR ALTER TRIGGER dbo.TRG_CouponWallet_Insert
ON dbo.USER_CouponWallet
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @now datetime2 = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'Taipei Standard Time' AS datetime2);
    DECLARE @reason nvarchar(100);

    SELECT TOP (1) @reason = CASE
            WHEN c.LeftQty <= 0 THEN N'領取失敗：優惠券庫存不足'
            WHEN c.IsActive = 0 THEN N'領取失敗：優惠券尚未啟用'
            WHEN c.Status <> 'pActive' THEN N'領取失敗：優惠券狀態不正確'
            WHEN c.StartDate > @now THEN N'領取失敗：活動尚未開始'
            WHEN c.EndDate < @now THEN N'領取失敗：活動已過期'
            ELSE N'領取失敗：已達此優惠券領取上限'
        END
    FROM inserted i
    JOIN dbo.MKT_Coupon c ON c.CouponId = i.CouponId
    WHERE c.LeftQty <= 0
       OR c.IsActive = 0
       OR c.Status <> 'pActive'
       OR c.StartDate > @now
       OR c.EndDate < @now
       -- 生日券每年重新算，只算同一年領的
       OR (SELECT COUNT(*) FROM dbo.USER_CouponWallet w
           WHERE w.UserNumberId = i.UserNumberId AND w.CouponId = i.CouponId
             AND (c.CouponName <> N'會員生日禮優惠' OR YEAR(w.ClaimedDate) = YEAR(i.ClaimedDate))) > c.UserLimit;

    IF @reason IS NOT NULL
    BEGIN
        RAISERROR(@reason, 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END

    UPDATE c SET c.LeftQty = c.LeftQty - n.Claimed
    FROM dbo.MKT_Coupon c
    JOIN (SELECT CouponId, COUNT(*) AS Claimed FROM inserted GROUP BY CouponId) n ON n.CouponId = c.CouponId;
END;
GO
