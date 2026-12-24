namespace VCC.Api.Controllers;

public static class ChatbotResilienceHelper
{
    // Câu trả lời dự phòng tức thì khi mất mạng hoặc API quá tải (không bao giờ báo lỗi đỏ)
    public static string GetOfflineFallbackReply(string userMessage)
    {
        var msg = (userMessage ?? "").ToLowerInvariant();
        if (msg.Contains("sấy giòn") || msg.Contains("say gion"))
            return "Công nghệ **Sấy Giòn chân không** tại VCC giúp giữ nguyên màu sắc, hương vị tự nhiên và độ giòn xốp không ngấy dầu. Bạn cần tư vấn thêm về sản phẩm hay dây chuyền sấy ạ? Hotline hỗ trợ nhanh: **0963.543.039**.";
        if (msg.Contains("sấy dẻo") || msg.Contains("say deo"))
            return "Công nghệ **Sấy Dẻo nhiệt độ thấp (35°C–55°C)** của VCC giúp trái cây giữ trọn độ mềm dẻo, vị ngọt thanh và màu sắc tươi tự nhiên. Bạn có thể gọi ngay **0963.543.039** để được tư vấn chi tiết nhé!";
        if (msg.Contains("thăng hoa") || msg.Contains("thang hoa"))
            return "Công nghệ **Sấy Thăng Hoa** bảo toàn tới **98% dưỡng chất**, hình dáng và màu sắc nguyên bản ở nhiệt độ âm sâu. Liên hệ ngay **0963.543.039** để đội ngũ kỹ thuật VCC hỗ trợ bạn ngay!";
        if (msg.Contains("cấp đông") || msg.Contains("cap dong") || msg.Contains("iqf"))
            return "Công nghệ **Cấp Đông Nhanh IQF** tại VCC khóa chặt độ tươi nguyên ở -35°C đến -45°C, sản phẩm tách rời không đóng tảng. Gọi ngay **0963.543.039** để nhận báo giá và tư vấn giải pháp ạ!";
        if (msg.Contains("giá") || msg.Contains("báo giá") || msg.Contains("liên hệ") || msg.Contains("sdt"))
            return "Để nhận báo giá chính xác nhất theo số lượng và yêu cầu kỹ thuật, bạn vui lòng gọi trực tiếp Hotline/Zalo VCC: **0963.543.039** hoặc để lại số điện thoại tại đây nhé!";

        return "Hiện kết nối mạng đang hơi chậm một chút, bạn vui lòng thử gửi lại câu hỏi sau vài giây hoặc liên hệ trực tiếp Hotline/Zalo VCC: **0963.543.039** để được hỗ trợ ngay lập tức ạ!";
    }

    // Tự động thử lại tối đa 2 lần nếu rớt mạng thoáng qua, kèm timeout 10 giây
    public static async Task<string> ExecuteWithRetryAsync(Func<CancellationToken, Task<string>> action, string userMessage, int maxRetries = 2)
    {
        for (int attempt = 0; attempt <= maxRetries; attempt++)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var result = await action(cts.Token);
                if (!string.IsNullOrWhiteSpace(result))
                    return result;
            }
            catch
            {
                if (attempt == maxRetries)
                    break;
                await Task.Delay(350 * (attempt + 1)); // Chờ 350ms rồi tự thử lại ngầm
            }
        }
        return GetOfflineFallbackReply(userMessage);
    }
}