# VCC_Full — Hệ thống Web Thương mại Điện tử & Trợ lý Ảo Tư vấn (Vietcold Chain)

Dự án nền tảng giới thiệu công nghệ chế biến nông sản (**Sấy Thăng Hoa, Sấy Giòn, Sấy Dẻo, Cấp Đông IQF**), quản lý bán hàng và tích hợp trợ lý ảo **Linh - Tư vấn viên VCC** (sử dụng Google Gemini AI + RAM Cache tốc độ cao), phát triển trên nền tảng **.NET 8.0 (Blazor & ASP.NET Core Web API)** theo kiến trúc **CQRS**.

---

## 1. Kiến trúc Dự án (CQRS) & Luồng hoạt động

1. **`VCC.Domain` (Tầng lõi):** Định nghĩa các thực thể dữ liệu (Entities: `Product`, `Category`, `Order`, `User`...) và các quy tắc nghiệp vụ cốt lõi.
2. **`VCC.Application` (Tầng nghiệp vụ - CQRS):** Tách biệt hoàn toàn luồng đọc và ghi dữ liệu:
   * **`Commands/`:** Xử lý các thao tác thay đổi dữ liệu (Thêm/Sửa/Xóa sản phẩm, Đặt hàng, Đăng nhập...).
   * **`Queries/`:** Xử lý truy vấn dữ liệu hiển thị (Lấy danh sách sản phẩm theo công nghệ chế biến, tìm kiếm, chi tiết sản phẩm...).
3. **`VCC.Infrastructure` (Tầng hạ tầng):** Chứa `DbContext` (Entity Framework Core), cấu hình ánh xạ bảng SQL Server, và các dịch vụ tích hợp bên ngoài (Email, lưu trữ...).
4. **`VCC.Api` (Backend REST API):**
   * `Program.cs`: Cấu hình Dependency Injection, `AddMemoryCache()`, CORS, Swagger và xác thực **JWT Bearer**.
   * `Controllers/`: Tiếp nhận HTTP Request từ Frontend (bao gồm API sản phẩm, đơn hàng và API xử lý hội thoại **Chatbot Linh**).
5. **`VCC.Web` (Frontend Blazor):**
   * `Components/Layout/MainLayout.razor`: Khung giao diện tổng thể, menu điều hướng (*Về chúng tôi* với 4 nhóm công nghệ chế biến), nút liên hệ nổi (`.vcc-float-contact`) và cửa sổ chat **Linh - Tư vấn viên VCC**.
   * `Pages/`: Các trang giao diện khách hàng (Trang chủ, Chi tiết sản phẩm, Giỏ hàng/Thanh toán) và trang quản trị (`/admin/...`).
   * `wwwroot/css/vcc.css`: Toàn bộ CSS tùy chỉnh giao diện, hiệu ứng hover submenu công nghệ và responsive trên mobile.

---

## 2. Hướng dẫn Cài đặt & Chạy dự án trên máy cá nhân (Local)

### Bước 1: Chuẩn bị môi trường
* Cài đặt **.NET 8.0 SDK** trở lên.
* Cài đặt **Visual Studio 2022** (chọn workload *ASP.NET and web development*) hoặc **VS Code** (kèm extension *C# Dev Kit*).
* Công cụ **Git** và **SQL Server**.

### Bước 2: Clone mã nguồn về máy
```bash
git clone https://github.com/1011111112222222222222222222/VCC_Full.git
cd VCC_Full
```

### Bước 3: Cấu hình biến môi trường (Bắt buộc trước khi chạy)
Vì lý do bảo mật, các khóa bí mật không được lưu cứng trên Git. Bạn cần tạo hoặc mở file **`appsettings.Development.json`** trong thư mục **`src/VCC.Api/`** và điền các thông số sau:

```json
{
  "ConnectionStrings": {
    "VccDb": "Server=<TEN_SERVER>;Database=<TEN_DB>;User Id=<USER>;Password=<MAT_KHAU>;TrustServerCertificate=True;"
  },
  "Jwt": {
    "Key": "CHUOI_KHOA_BI_MAT_JWT_DAI_IT_NHAT_32_KY_TU",
    "Issuer": "VCC.Api",
    "Audience": "VCC.Web"
  },
  "Gemini": {
    "ApiKey": "API_KEY_GOOGLE_GEMINI_CUA_BAN"
  }
}
```
*(Đồng thời kiểm tra file `appsettings.json` hoặc `appsettings.Development.json` trong **`src/VCC.Web/`** để đảm bảo địa chỉ `ApiBaseUrl` trỏ đúng về cổng `https://localhost:7xxx` của `VCC.Api`).*

### Bước 4: Khôi phục thư viện & Khởi chạy
* **Cách 1 — Chạy bằng Visual Studio 2022 (Khuyên dùng):**
  1. Mở file Solution (`.sln`).
  2. Chuột phải vào Solution trên thanh *Solution Explorer* -> chọn **Configure Startup Projects...**
  3. Chọn **Multiple startup projects** -> đặt Action là **Start** cho cả **`VCC.Api`** và **`VCC.Web`**.
  4. Nhấn **F5** (hoặc `Ctrl + F5`) để chạy đồng thời Backend và Frontend.

* **Cách 2 — Chạy bằng dòng lệnh (PowerShell/Terminal):**
  ```bash
  dotnet restore
  dotnet build --configuration Release
  ```
  Mở 2 cửa sổ Terminal riêng biệt để chạy song song:
  ```bash
  # Terminal 1: Chạy Backend API
  dotnet run --project src/VCC.Api

  # Terminal 2: Chạy Frontend Blazor
  dotnet run --project src/VCC.Web
  ```

---

## 3. Hướng dẫn Bảo trì (Maintain) & Vận hành

### A. Bảo trì Chatbot "Linh - Tư vấn viên VCC"
* **Model AI & Tốc độ:** Bot sử dụng model **`gemini-2.5-flash`** với cấu hình tối giản token và tắt độ trễ suy nghĩ (`thinkingBudget: 0`) để đạt tốc độ phản hồi nhanh nhất.
* **Cơ chế RAM Cache (`IMemoryCache`):** Danh sách sản phẩm và bảng giá bán lẻ cung cấp cho bot được lưu trong bộ nhớ RAM **30 phút** (key: `vcc_bot_products`) nhằm giảm tải truy vấn Database.
  * *Lưu ý:* Khi cập nhật giá mới trong trang quản trị Admin, nếu muốn bot nhận giá mới ngay lập tức mà không chờ hết 30 phút, hãy bấm **Manual Deploy -> Restart** dịch vụ trên Render.

### B. Quy tắc bảo mật Git (Tránh bị GitHub chặn Push)
* **Tuyệt đối không** dán trực tiếp API Key (Google Gemini, mật khẩu SQL, JWT Key) vào file `appsettings.json` rồi push lên Git. GitHub Secret Scanning sẽ tự động chặn lệnh `git push`.
* Luôn sử dụng `appsettings.Development.json` (đã được liệt kê trong `.gitignore`) khi chạy ở máy cá nhân.

### C. Quy trình Deploy lên Render (Production)
1. **Cấu hình Environment Variables trên Render Dashboard:**
   Nhập đầy đủ các biến môi trường (sử dụng dấu gạch dưới đôi `__` thay cho dấu hai chấm `:`):
   * `ConnectionStrings__VccDb`
   * `Jwt__Key`
   * `Gemini__ApiKey`
2. **Đẩy code cập nhật:**
   ```bash
   git add .
   git commit -m "chore: update features"
   git push origin main
   ```
   Render sẽ tự động nhận diện thay đổi từ nhánh kết nối, tiến hành build và cập nhật hệ thống sau khoảng 2–4 phút.