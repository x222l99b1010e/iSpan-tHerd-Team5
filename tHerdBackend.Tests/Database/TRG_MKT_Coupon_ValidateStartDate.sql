-- 優惠券不能比活動早開始。內容和正式資料庫的相同，改了正式的這裡也要改
CREATE OR ALTER TRIGGER dbo.TRG_MKT_Coupon_ValidateStartDate
ON dbo.MKT_Coupon
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM inserted i
        JOIN dbo.MKT_Campaign c ON i.CampaignId = c.CampaignId
        WHERE i.StartDate < c.StartDate
    )
    BEGIN
        RAISERROR(N'優惠券的開始日不能早於活動的開始日', 16, 1);
        ROLLBACK TRANSACTION;
    END
END;
GO
