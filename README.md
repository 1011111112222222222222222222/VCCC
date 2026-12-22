# VCC – Vietcold Chain · .NET 8 · Clean Architecture + CQRS

## 5 tầng (layer)

```
src
├─ VCC.Domain          (1) Domain         – Entity + hành vi nghiệp vụ. Không phụ thuộc gì.
├─ VCC.Application     (2) Application    – CQRS: Command / Query / Handler + các "port" (interface). Chỉ phụ thuộc Domain.
├─ VCC.Infrastructure  (3) Infrastructure – EF Core + SQL Server, JWT, BCrypt, AES-GCM, SMTP. Cài đặt các port của Application.
├─ VCC.Api             (4) Presentation   – ASP.NET Core Web API: controller mỏng, chỉ gọi IDispatcher.
├─ VCC.Web             (5) UI             – Blazor: chỉ gọi API (HTTP), không biết SQL/Domain.
└─ VCC.Contracts       (gói DTO dùng chung API ⇄ Blazor, không chứa logic)
```

Chiều phụ thuộc (mũi tên = "tham chiếu tới"):

```
Web ──► Contracts
Api ──► Application ──► Domain
 │          │
 │          └──► Contracts
 └──► Infrastructure ──► Application
```
Domain/Application **không** biết SQL Server, JWT, SMTP; Infrastructure được "cắm" vào qua DI trong `Program.cs`.

## CQRS

| | Command (ghi) | Query (đọc) |
|---|---|---|
| Interface | `ICommand<TResult>` / `ICommandHandler` | `IQuery<TResult>` / `IQueryHandler` |
| Truy cập DB | `IWriteDbContext` → `VccDbContext` (tracking, SaveChanges) | `IReadDbContext` → `VccReadDbContext` (**NoTracking**, chỉ `IQueryable`, SaveChanges bị chặn) |
| Ví dụ | `PlaceOrderCommand`, `UpdateProductCommand`, `AdminLoginCommand` | `ListOrdersQuery`, `GetProductBySlugQuery`, `GetSiteSettingsQuery` |

* `IDispatcher` (`Application/Common/Cqrs.cs`) là cửa duy nhất: `await bus.Send(new XxxCommand(...))` / `await bus.Query(new XxxQuery(...))`.
* Handler tự đăng ký bằng quét assembly (`AddApplication()`), không cần MediatR.
* Handler gọi chéo module qua dispatcher (vd. `PlaceOrderHandler` → `GetSiteSettingsQuery` để lấy phí ship, → `SendEmailCommand` để gửi mail).
* Hai DbContext cùng trỏ một database – muốn tách read-DB sau này chỉ cần đổi connection string của `VccReadDbContext`.

## 5 module nghiệp vụ (có trong từng tầng)

| Module | Domain | Application | Controller (Api) | Blazor (Web) |
|---|---|---|---|---|
| Identity | AdminAccount, User | `Identity/IdentityCommands.cs`, `IdentityQueries.cs` | IdentityControllers | `Modules/Identity` |
| Catalog | Product | `Catalog/…` | CatalogControllers | `Modules/Catalog` |
| Sales | Order, OrderItem | `Sales/…` | SalesControllers | `Modules/Sales` |
| Content | SiteSetting | `Content/…` | ContentControllers | `Modules/Content` |
| Communication | ContactMessage, EmailLog | `Communication/…` | CommunicationControllers | `Modules/Communication` |

## Thêm một use case mới (ví dụ)
1. `Application/<Module>/…Commands.cs` (hoặc `…Queries.cs`): khai báo `record XxxCommand(...) : ICommand<T>` + `class XxxHandler : ICommandHandler<XxxCommand,T>`.
2. Thêm action trong controller của module: `bus.Send(new XxxCommand(...))`.
3. Thêm hàm gọi trong `Web/Modules/<Module>/<Module>Api.cs` + trang Razor nếu cần.

## Chạy thử
1. Chạy `vcc_db.sql` (script T-SQL của bạn) trên SQL Server – đặt file vào `database/`.
2. Sửa `src/VCC.Api/appsettings.json`: `ConnectionStrings:VccDb`, `Jwt:Key`, `Security:EncryptionKey`, `Security:EmailIndexKey`, (tùy chọn) `Bootstrap:*`, `Smtp:*`.
3. `dotnet run --project src/VCC.Api`  → https://localhost:7100/swagger
4. `dotnet run --project src/VCC.Web`  → https://localhost:7200
5. Copy ảnh `/assets/images/...` vào `src/VCC.Web/wwwroot/assets/images/`.

## Ghi chú
* `admin_accounts.emailEnc/nameEnc` là AES-256-GCM `v1.{iv}.{tag}.{cipher}`, `emailIndex` là hash 64 hex – cần đúng khóa cũ (xem `Infrastructure/Security/SecurityServices.cs`) hoặc dùng `Bootstrap` để tạo ADMIN mới.
* Không dùng migration: tên cột camelCase map đúng theo script SQL (`Infrastructure/Persistence/VccModel.cs`).
* Phân quyền: ADMIN · MANAGER · SALE · CUSTOMER.
