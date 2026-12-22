-- Tối ưu hóa Index cho bảng Products phục vụ hàng triệu bản ghi (Web & Admin)
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Products')
BEGIN
    -- Index phục vụ lọc danh mục + sản phẩm đang bán + sắp xếp mới nhất
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Products_Category_Active_Created' AND object_id = OBJECT_ID('Products'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_Products_Category_Active_Created
        ON Products (CategoryId, IsActive, CreatedAt DESC)
        INCLUDE (Title, Slug, RetailPrice, IsRetail, RetailWeight);
    END

    -- Index phục vụ tra cứu chi tiết theo Slug siêu tốc (O(log N))
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Products_Slug_Unique' AND object_id = OBJECT_ID('Products'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_Products_Slug_Unique
        ON Products (Slug);
    END

    -- Index phục vụ tìm kiếm trong Admin & Web
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Products_Title' AND object_id = OBJECT_ID('Products'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_Products_Title
        ON Products (Title);
    END
END
