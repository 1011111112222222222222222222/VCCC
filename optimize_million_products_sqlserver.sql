-- CHẠY FILE NÀY TRONG SSMS (SQL SERVER MANAGEMENT STUDIO)
-- Kiểm tra lại tên bảng [Products] và tên cột cho khớp với DB trước khi bấm Execute (F5)

SET NOCOUNT ON;
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Products_Active_Id_Covering' AND object_id = OBJECT_ID('dbo.Products'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Products_Active_Id_Covering
    ON dbo.Products (IsActive, Id DESC)
    INCLUDE (Name, Slug, Price, ImageUrl, CategoryId)
    WHERE IsActive = 1;
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Products_Category_Active_Covering' AND object_id = OBJECT_ID('dbo.Products'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Products_Category_Active_Covering
    ON dbo.Products (CategoryId, IsActive, Id DESC)
    INCLUDE (Name, Slug, Price, ImageUrl)
    WHERE IsActive = 1;
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Products_Name_Search' AND object_id = OBJECT_ID('dbo.Products'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Products_Name_Search
    ON dbo.Products (Name)
    INCLUDE (Price, ImageUrl, IsActive);
END
GO

UPDATE STATISTICS dbo.Products WITH FULLSCAN;
GO