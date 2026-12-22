using System.Globalization;

namespace VCC.Application.Sales;

internal static class EmailFormat
{
    private static readonly NumberFormatInfo Vnd = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };

    public static string Money(double value) => value.ToString("N0", Vnd) + " ₫";

    public static string Status(string status) => status.ToLowerInvariant() switch
    {
        "pending" => "Chờ xử lý",
        "confirmed" => "Đã xác nhận",
        "processing" => "Đang xử lý",
        "shipping" => "Đang giao hàng",
        "completed" => "Hoàn thành",
        "cancelled" => "Đã hủy",
        _ => status
    };
}