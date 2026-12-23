# VCC_Full - Hệ thống Web & Chatbot Tư vấn VCC (Vietcold Chain)

Dự án nền tảng thương mại điện tử, giới thiệu công nghệ chế biến nông sản (Sấy thăng hoa, Sấy giòn, Sấy dẻo, Cấp đông IQF) và trợ lý ảo **Linh - Tư vấn viên VCC**, xây dựng trên kiến trúc **Blazor / .NET Core (CQRS)**.

---

## 1. Hướng dẫn Clone & Chạy dự án trên máy cá nhân (Local)

### Yêu cầu môi trường
* **.NET SDK** (phiên bản tương ứng trong file `.csproj`, thường là .NET 8.0 trở lên)
* **Visual Studio 2022** hoặc **VS Code** (kèm C# Dev Kit)
* **Git**

### Các bước thực hiện
1. **Clone mã nguồn về máy:**
   ```bash
   git clone https://github.com
   cd VCC_Full
   ```

2. **Cấu hình biến môi trường (Không commit file này lên Git):**
   * Tạo hoặc chỉnh sửa `appsettings.Development.json` trong thư mục API (`src/VCC.Api/`) và Web (`src/VCC.Web/`).
   * Điền đầy đủ các khóa cấu hình:
     * `ConnectionStrings:VccDb`: Chuỗi kết nối cơ sở dữ liệu.
     * `Jwt:Key`: Khóa bí mật xác thực JWT.
     * `Gemini:ApiKey`: Khóa API cho Chatbot Linh.
     * `Api:BaseUrl`: Đường dẫn API nội bộ (ví dụ `https://localhost:7xxx/`).

3. **Khôi phục gói thư viện & Chạy dự án:**
   ```bash
   dotnet restore
   dotnet build
   ```
   * Chạy đồng thời 2 project: **`VCC.Api`** (Backend) và **`VCC.Web`** (Frontend Blazor).

---

## 2. Bản đồ đọc code (Cấu trúc kiến trúc CQRS)

Dự án được chia tầng rõ ràng để dễ mở rộng và bảo trì:

* **`src/VCC.Domain`**: Chứa các thực thể cốt lõi (Entities như `Product`, `Category`, `Order`...) và quy tắc nghiệp vụ cơ bản.
* **`src/VCC.Application`**: Chứa logic xử lý theo mô hình **CQRS** (Commands & Queries).
  * Muốn sửa logic thêm/sửa/xóa sản phẩm hoặc danh mục -> Tìm trong các thư mục `Commands/` và `Queries/`.
* **`src/VCC.Infrastructure`**: Chứa `DbContext`, cấu hình Entity Framework Core, kết nối Database và các dịch vụ bên ngoài.
* **`src/VCC.Api`**: Cổng giao tiếp REST API.
  * `Controllers/`: Nơi tiếp nhận request từ Frontend (bao gồm `ChatController` xử lý AI Chatbot và các API quản trị).
  * `Program.cs`: Nơi đăng ký Dependency Injection, `IMemoryCache`, CORS, và JWT Authentication.
* **`src/VCC.Web`**: Giao diện người dùng (Blazor).
  * `Components/Layout/MainLayout.razor`: Bố cục chính, thanh điều hướng, nút liên hệ nổi và khung chat **Linh - Tư vấn viên VCC**.
  * `Pages/`: Các trang hiển thị sản phẩm, công nghệ chế biến và trang quản trị (`/admin/...`).
  * `wwwroot/css/`: Chứa file định dạng giao diện (`vcc.css`).

---

## 3. Quy trình Bảo trì (Maintain) & Deploy

### A. Bảo trì Chatbot & Cập nhật bảng giá
* **Cơ chế Cache (`IMemoryCache`):** Danh sách sản phẩm và bảng giá gửi cho AI được lưu trên RAM trong **30 phút** (`vcc_bot_products`) để tối ưu tốc độ phản hồi. Khi cập nhật giá mới trong trang Admin, dữ liệu sẽ tự động làm mới sau tối đa 30 phút (hoặc ngay lập tức khi restart service trên Render).
* **Tối ưu AI:** Hệ thống sử dụng model `gemini-2.5-flash` với giới hạn token ngắn gọn để đảm bảo tốc độ phản hồi nhanh nhất.

### B. Quy tắc bảo mật trước khi Push Git
* **Tuyệt đối không** dán trực tiếp API Key (Google Cloud/Gemini) hoặc mật khẩu Database vào file `appsettings.json` rồi push lên Git (GitHub Push Protection sẽ chặn và khóa key).
* Luôn cấu hình các khóa bí mật này trong mục **Environment Variables** trên **Render Dashboard** (dùng dấu gạch dưới đôi `__` thay cho dấu hai chấm `:`, ví dụ: `Jwt__Key`, `ConnectionStrings__VccDb`).

### C. Quy trình Deploy lên Render
1. Kiểm tra biên dịch ở máy local:
   ```bash
   dotnet build --configuration Release
   ```
2. Đẩy code lên nhánh triển khai (ví dụ `TonyTan1997` hoặc `main`):
   ```bash
   git add .
   git commit -m "chore: update code and documentation"
   git push origin <ten-nhanh>
   ```
3. Render sẽ tự động nhận diện commit mới, build và cập nhật trang web sau vài phút.

