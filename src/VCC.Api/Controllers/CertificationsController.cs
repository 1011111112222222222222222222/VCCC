using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace VCC.Api.Controllers;

[ApiController]
[Route("api/content/certifications")]
public class CertificationsController : ControllerBase
{
    private readonly IConfiguration _config;

    public CertificationsController(IConfiguration config)
    {
        _config = config;
    }

    private string GetConnStr() =>
        _config.GetConnectionString("VccDb")
        ?? _config["ConnectionStrings:VccDb"]
        ?? Environment.GetEnvironmentVariable("ConnectionStrings__VccDb")
        ?? _config.GetConnectionString("DefaultConnection")
        ?? _config["ConnectionStrings:DefaultConnection"]
        ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
        ?? "";

    private static async Task EnsureTableAsync(SqlConnection conn)
    {
        const string ddl = @"
IF OBJECT_ID('dbo.certifications', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.certifications (
        id NVARCHAR(64) NOT NULL PRIMARY KEY,
        code NVARCHAR(100) NOT NULL,
        titleVi NVARCHAR(255) NOT NULL,
        titleEn NVARCHAR(255) NOT NULL,
        imageUrl NVARCHAR(MAX) NOT NULL,
        sortOrder INT NOT NULL DEFAULT 0,
        isActive BIT NOT NULL DEFAULT 1,
        updatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
    INSERT INTO dbo.certifications (id, code, titleVi, titleEn, imageUrl, sortOrder, isActive) VALUES
    ('cert-fda', 'FDA', N'Chứng nhận FDA', 'FDA certification', '/assets/images/certifications/cert_fda.webp', 1, 1),
    ('cert-haccp', 'HACCP', N'Chứng nhận HACCP', 'HACCP certification', '/assets/images/certifications/cert_haccp.webp', 2, 1),
    ('cert-iso', 'ISO 22000', N'Chứng nhận ISO 22000', 'ISO 22000 certification', '/assets/images/certifications/cert_iso_22000.webp', 3, 1),
    ('cert-halal', 'HALAL', N'Chứng nhận HALAL', 'HALAL certification', '/assets/images/certifications/cert_halal.webp', 4, 1);
END
ELSE
BEGIN
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.certifications') AND name = 'imageUrl' AND max_length <> -1)
        ALTER TABLE dbo.certifications ALTER COLUMN imageUrl NVARCHAR(MAX) NOT NULL;
END";
        await using var cmd = new SqlCommand(ddl, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false)
    {
        var list = new List<CertificationDto>();
        await using var conn = new SqlConnection(GetConnStr());
        await conn.OpenAsync();
        await EnsureTableAsync(conn);

        var sql = includeInactive
            ? "SELECT id, code, titleVi, titleEn, imageUrl, sortOrder, isActive FROM dbo.certifications ORDER BY sortOrder, code"
            : "SELECT id, code, titleVi, titleEn, imageUrl, sortOrder, isActive FROM dbo.certifications WHERE isActive = 1 ORDER BY sortOrder, code";

        await using var cmd = new SqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new CertificationDto
            {
                Id = reader.GetString(0),
                Code = reader.GetString(1),
                TitleVi = reader.GetString(2),
                TitleEn = reader.GetString(3),
                ImageUrl = reader.GetString(4),
                SortOrder = reader.GetInt32(5),
                IsActive = reader.GetBoolean(6)
            });
        }
        return Ok(list);
    }

    [HttpPost]
    public async Task<IActionResult> Upsert([FromBody] CertificationDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.ImageUrl))
            return BadRequest("Mã chứng nhận và hình ảnh không được để trống.");

        var id = string.IsNullOrWhiteSpace(dto.Id) ? $"cert-{Guid.NewGuid():N}" : dto.Id;
        await using var conn = new SqlConnection(GetConnStr());
        await conn.OpenAsync();
        await EnsureTableAsync(conn);

        const string sql = @"
MERGE dbo.certifications AS target
USING (SELECT @Id AS id) AS source ON target.id = source.id
WHEN MATCHED THEN
    UPDATE SET code = @Code, titleVi = @TitleVi, titleEn = @TitleEn, imageUrl = @ImageUrl, sortOrder = @SortOrder, isActive = @IsActive, updatedAt = GETUTCDATE()
WHEN NOT MATCHED THEN
    INSERT (id, code, titleVi, titleEn, imageUrl, sortOrder, isActive, updatedAt)
    VALUES (@Id, @Code, @TitleVi, @TitleEn, @ImageUrl, @SortOrder, @IsActive, GETUTCDATE());";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Id", id);
        cmd.Parameters.AddWithValue("@Code", dto.Code.Trim());
        cmd.Parameters.AddWithValue("@TitleVi", string.IsNullOrWhiteSpace(dto.TitleVi) ? $"Chứng nhận {dto.Code}" : dto.TitleVi.Trim());
        cmd.Parameters.AddWithValue("@TitleEn", string.IsNullOrWhiteSpace(dto.TitleEn) ? $"{dto.Code} certification" : dto.TitleEn.Trim());
        cmd.Parameters.AddWithValue("@ImageUrl", dto.ImageUrl.Trim());
        cmd.Parameters.AddWithValue("@SortOrder", dto.SortOrder);
        cmd.Parameters.AddWithValue("@IsActive", dto.IsActive);

        await cmd.ExecuteNonQueryAsync();
        dto.Id = id;
        return Ok(dto);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        await using var conn = new SqlConnection(GetConnStr());
        await conn.OpenAsync();
        await EnsureTableAsync(conn);
        await using var cmd = new SqlCommand("DELETE FROM dbo.certifications WHERE id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await cmd.ExecuteNonQueryAsync();
        return Ok();
    }

    public class CertificationDto
    {
        public string Id { get; set; } = "";
        public string Code { get; set; } = "";
        public string TitleVi { get; set; } = "";
        public string TitleEn { get; set; } = "";
        public string ImageUrl { get; set; } = "";
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
