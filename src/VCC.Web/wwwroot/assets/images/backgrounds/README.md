# Hướng dẫn Thay đổi Ảnh Nền các Phân Đoạn (Section Backgrounds Guide)

Thư mục này chứa toàn bộ các ảnh nền mờ chuyển tiếp cho từng phân đoạn trên trang chủ Vietcold Chain (VCC). Khi bạn có ảnh chụp thực tế hoặc ảnh đồ họa mới, chỉ cần lưu đè lên các tệp tương ứng cùng tên (hoặc dùng định dạng `.webp`, `.jpg`, `.png`).

### 1. Danh sách Tệp & Phân Đoạn Tương Ứng

| Tên Tệp | Phân Đoạn Trên Trang Chủ | Khuyến Nghị Nội Dung Ảnh |
| :--- | :--- | :--- |
| `bg_section_metrics.webp` | **Số liệu & Năng lực Vận hành** (MetricsBar) | Hình ảnh kệ kho lạnh pallet, cảm biến IoT hoặc công nhân vận hành. |
| `bg_section_products.webp` | **Sản phẩm Sấy Thăng hoa Xuất khẩu** (FeaturedProducts) | Hình ảnh buồng sấy chân không FD, khay nông sản sấy hoặc trái cây nhiệt đới. |
| `bg_section_infrastructure.webp` | **Hạ tầng Kho Lạnh & Phòng Sạch** (InfrastructureSection) | Toàn cảnh kho âm sâu (-25°C), phòng sạch Class 100,000 hoặc dock xuất nhập cont. |
| `bg_section_certifications.webp` | **Tiêu chuẩn An toàn Thực phẩm Quốc tế** (CertificationsSection) | Phòng thí nghiệm vi sinh kiểm định chất lượng, kỹ thuật viên QC hoặc lab test. |
| `bg_section_process.webp` | **4 Bước Làm Việc Tinh Gọn B2B** (ProcessSection) | Cảng biển xuất khẩu quốc tế (Cát Lái, Hiệp Phước), tàu container reefer hoặc logistics. |
| `bg_section_rfq.webp` | **Gửi Yêu Cầu Báo Giá & Thông Số Kỹ Thuật** (QuickRfqSection) | Văn phòng kinh doanh xuất nhập khẩu B2B, ký kết hợp đồng thương mại quốc tế. |

### 2. Quy Cách Kỹ Thuật Chuẩn
- **Kích thước khuyến nghị:** `1920 x 1080 px` (Tỷ lệ 16:9).
- **Định dạng tối ưu:** `.webp` (giúp tải trang nhanh, nhẹ < 100KB) hoặc `.jpg` nén 80%.
- **Hiệu ứng:** Nên làm mờ nhẹ (Gaussian Blur ~15-25px) hoặc giảm độ bão hòa màu nhẹ. Trên code đã có sẵn lớp phủ `bg-gradient-to-b from-slate-950 via-slate-950/90 to-slate-950` và `opacity-20` nên ảnh của bạn dù sáng hay tối cũng sẽ tự động chuyển màu mượt mà với tông nền của website.
