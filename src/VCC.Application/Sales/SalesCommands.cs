using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using VCC.Application.Common;
using VCC.Application.Communication;
using VCC.Application.Content;
using VCC.Contracts.Catalog;
using VCC.Contracts.Sales;
using VCC.Domain.Sales;
using Microsoft.Extensions.DependencyInjection;
namespace VCC.Application.Sales;

public record PlaceOrderCommand(CreateOrderRequest Request, string? UserId) : ICommand<OrderDto>;

/// <summary>Write side of Sales. Reads products from the read store, settings + e-mail through other modules' queries/commands.</summary>
public class PlaceOrderHandler(
    IWriteDbContext db,
    IReadDbContext read,
    IDispatcher dispatcher,
    IConfiguration cfg,
    IServiceScopeFactory scopeFactory) : ICommandHandler<PlaceOrderCommand, OrderDto>
{
    public async Task<OrderDto> Handle(PlaceOrderCommand cmd, CancellationToken ct)
    {
        var r = cmd.Request;
        var isRetail = r.OrderType == OrderTypes.B2CRetail;
        if (!isRetail && r.OrderType != OrderTypes.B2BRfq) throw AppException.BadRequest("Loại đơn hàng không hợp lệ.");
        if (string.IsNullOrWhiteSpace(r.CustomerName)) throw AppException.BadRequest("Vui lòng nhập họ tên.");
        if (string.IsNullOrWhiteSpace(r.CustomerPhone) || r.CustomerPhone.Count(char.IsDigit) < 8) throw AppException.BadRequest("Số điện thoại không hợp lệ.");
        if (isRetail && string.IsNullOrWhiteSpace(r.Address)) throw AppException.BadRequest("Vui lòng nhập địa chỉ giao hàng.");
        if (!isRetail && (string.IsNullOrWhiteSpace(r.CustomerEmail) || !r.CustomerEmail.Contains('@'))) throw AppException.BadRequest("Yêu cầu báo giá cần email hợp lệ.");
        if (isRetail && (string.IsNullOrWhiteSpace(r.CustomerEmail) || !r.CustomerEmail.Contains('@'))) throw AppException.BadRequest("Đơn hàng cần email hợp lệ để gửi xác nhận.");
        if (r.Items.Count is 0 or > 50) throw AppException.BadRequest("Giỏ hàng trống hoặc quá nhiều sản phẩm.");

        var ids = r.Items.Select(i => i.ProductId).Distinct().ToList();
        var map = (await read.Products.Where(p => ids.Contains(p.Id)).ToListAsync(ct)).ToDictionary(p => p.Id);

        var order = new Order
        {
            OrderType = r.OrderType,
            CustomerName = r.CustomerName.Trim(),
            CustomerEmail = r.CustomerEmail?.Trim() ?? "",
            CustomerPhone = r.CustomerPhone.Trim(),
            CustomerCompany = r.CustomerCompany,
            CustomerTaxId = r.CustomerTaxId,
            CustomerCountry = r.CustomerCountry ?? "Vietnam",
            Address = r.Address,
            Incoterms = r.Incoterms,
            Notes = r.Notes,
            PaymentMethod = isRetail ? NormalizePayment(r.PaymentMethod) : null,
            UserId = cmd.UserId
        };
        order.OrderNumber = await NewOrderNumberAsync(isRetail, ct);

        foreach (var i in r.Items)
        {
            if (i.Quantity is < 1 or > 100000) throw AppException.BadRequest("Số lượng không hợp lệ.");
            if (!map.TryGetValue(i.ProductId ?? "", out var p) || !p.IsActive) throw AppException.BadRequest($"Sản phẩm '{i.ProductId}' không tồn tại hoặc đã ngừng bán.");

            double price = 0;
            if (isRetail)
            {
                if (!p.IsRetail) throw AppException.BadRequest($"'{p.TitleVi}' không bán lẻ.");
                price = ResolveRetailPrice(p.Specs, p.RetailPrice, i.OptionLabel, p.TitleVi);
            }
            order.AddItem(new OrderItem
            {
                ProductId = p.Id,
                ProductTitleVi = p.TitleVi,
                ProductTitleEn = p.TitleEn,
                OptionLabel = i.OptionLabel,
                Packaging = isRetail ? null : p.Packaging,
                Unit = p.RetailWeight,
                Quantity = i.Quantity,
                Price = price,
                CustomNotes = i.CustomNotes
            });
        }

        double shipping = 0;
        if (isRetail)
        {
            var settings = (await dispatcher.Query(new GetSiteSettingsQuery(), ct)).Content;
            var fee = SiteSettingsJson.Number(settings, "shippingFee", 25000);
            var free = SiteSettingsJson.Number(settings, "freeShippingThreshold", 200000);
            var subtotal = order.Items.Sum(x => x.Price * x.Quantity);
            shipping = free > 0 && subtotal >= free ? 0 : fee;
        }
        order.Recalculate(shipping);

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        var emailCommands = new List<SendEmailCommand>();

        if (!string.IsNullOrEmpty(order.CustomerEmail))
        {
            var subject = isRetail
                ? $"Vietcold Chain - Xác nhận đơn hàng {order.OrderNumber}"
                : $"Vietcold Chain - Đã nhận yêu cầu báo giá {order.OrderNumber}";
            emailCommands.Add(new SendEmailCommand(
                order.CustomerEmail,
                subject,
                isRetail ? "order_created" : "rfq_created",
                isRetail ? "order.created" : "rfq.created",
                OrderEmail.Created(order),
                new { order.OrderNumber, order.Total, order.OrderType }));
        }

        var notificationEmail = cfg["Smtp:NotificationEmail"]?.Trim();
        if (string.IsNullOrWhiteSpace(notificationEmail)) notificationEmail = cfg["ADMIN_EMAIL"]?.Trim();
        if (!string.IsNullOrWhiteSpace(notificationEmail) &&
            !notificationEmail.Equals(order.CustomerEmail, StringComparison.OrdinalIgnoreCase))
        {
            emailCommands.Add(new SendEmailCommand(
                notificationEmail,
                $"[VCC] Đơn mới {order.OrderNumber} - {order.CustomerName}",
                isRetail ? "order_notification" : "rfq_notification",
                isRetail ? "order.notification" : "rfq.notification",
                OrderEmail.Created(order, true),
                new { order.OrderNumber, order.CustomerName, order.CustomerPhone, order.Total, order.OrderType }));
        }

        if (emailCommands.Count > 0)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var scopedDispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();
                    foreach (var mailCmd in emailCommands)
                    {
                        await scopedDispatcher.Send(mailCmd, CancellationToken.None);
                    }
                }
                catch
                {
                    // Lỗi đã được SmtpEmailSender ghi log và lưu vào bảng email_logs
                }
            });
        }

        return OrderMapper.ToDto(order);
    }

    private static string NormalizePayment(string? m) => m?.ToLowerInvariant() switch { "vietqr" => "vietqr", "bank_transfer" => "bank_transfer", _ => "cod" };

    private static double ResolveRetailPrice(string? specs, double? basePrice, string? label, string title)
    {
        var options = ProductSpecs.ParseOptions(specs);
        if (options.Count > 0 && !string.IsNullOrWhiteSpace(label))
            return (options.FirstOrDefault(x => x.Label == label) ?? throw AppException.BadRequest($"Quy cách '{label}' của '{title}' không hợp lệ.")).Price;
        return basePrice ?? throw AppException.BadRequest($"'{title}' chưa có giá bán lẻ.");
    }

    private async Task<string> NewOrderNumberAsync(bool retail, CancellationToken ct)
    {
        var kind = retail ? "RET" : "RFQ";
        for (var i = 0; i < 10; i++)
        {
            var no = $"VCC-{kind}-{DateTime.Now:yyyyMMdd}-{Random.Shared.Next(1000, 10000)}";
            if (!await read.Orders.AnyAsync(o => o.OrderNumber == no, ct)) return no;
        }
        return $"VCC-{kind}-{DateTime.Now:yyyyMMddHHmmss}";
    }
}
public record UpdateOrderCommand(string Id, UpdateOrderRequest Request) : ICommand<OrderDto>;

public class UpdateOrderHandler(IWriteDbContext db, IDispatcher dispatcher) : ICommandHandler<UpdateOrderCommand, OrderDto>
{
    public async Task<OrderDto> Handle(UpdateOrderCommand c, CancellationToken ct)
    {
        var r = c.Request;
        if (!OrderStatuses.All.Contains(r.Status)) throw AppException.BadRequest("Trạng thái không hợp lệ.");
        if (!OrderStatuses.Payment.Contains(r.PaymentStatus)) throw AppException.BadRequest("Trạng thái thanh toán không hợp lệ.");
        var o = await db.Orders.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == c.Id, ct) ?? throw AppException.NotFound("Không tìm thấy đơn hàng.");

        var statusChanged = o.Status != r.Status;
        o.Status = r.Status; o.PaymentStatus = r.PaymentStatus; o.SalesNotes = r.SalesNotes;
        if (r.Discount is { } d && d >= 0) o.ApplyDiscount(d);
        await db.SaveChangesAsync(ct);

        if (statusChanged && !string.IsNullOrEmpty(o.CustomerEmail))
        {
            await dispatcher.Send(new SendEmailCommand(o.CustomerEmail, $"Vietcold Chain - Đơn {o.OrderNumber}: {EmailFormat.Status(o.Status)}", "order_status", "order.status", OrderEmail.StatusChanged(o), new { o.OrderNumber, o.Status }), ct);
        }
        return OrderMapper.ToDto(o);
    }
}

/// <summary>Giao diện HTML của mail đơn hàng. Dùng bảng và style inline để hiển thị ổn trên Gmail, Outlook.</summary>
internal static class OrderEmail
{
    private const string Table = "role='presentation' width='100%' cellpadding='0' cellspacing='0' style='border-collapse:collapse'";

    private static string E(string? text) => WebUtility.HtmlEncode(text ?? "");

    public static string Created(Order order, bool internalCopy = false)
    {
        var isRfq = order.OrderType == OrderTypes.B2BRfq;

        var heading = internalCopy
            ? (isRfq ? "Yêu cầu báo giá mới" : "Đơn hàng mới")
            : (isRfq ? "Đã nhận yêu cầu báo giá" : "Cảm ơn bạn đã đặt hàng!");

        var intro = internalCopy
            ? $"<b>{E(order.CustomerName)}</b> vừa gửi {(isRfq ? "yêu cầu báo giá" : "đơn hàng")} trên website."
            : $"Xin chào <b>{E(order.CustomerName)}</b>,<br>" + (isRfq
                ? "Chúng tôi đã nhận yêu cầu báo giá của bạn và sẽ liên hệ sớm nhất."
                : "Chúng tôi đã nhận đơn hàng của bạn và đang xử lý.");

        var rows = new StringBuilder();
        foreach (var item in order.Items)
        {
            var option = string.IsNullOrWhiteSpace(item.OptionLabel) ? "" : E(item.OptionLabel) + " · ";
            var detail = isRfq
                ? $"{option}Số lượng: {item.Quantity}"
                : $"{option}{item.Quantity} × {EmailFormat.Money(item.Price)}";
            var total = isRfq ? "Chờ báo giá" : EmailFormat.Money(item.Price * item.Quantity);

            rows.Append($"""
                <tr>
                  <td style='padding:12px 8px 12px 0;border-bottom:1px solid #e5e7eb'>
                    <div style='font-weight:bold'>{E(item.ProductTitleVi)}</div>
                    <div style='font-size:12px;color:#64748b'>{detail}</div>
                  </td>
                  <td align='right' style='padding:12px 0;border-bottom:1px solid #e5e7eb;white-space:nowrap;font-weight:bold'>{total}</td>
                </tr>
                """);
        }

        var summary = isRfq ? "" : $"""
            <table {Table}>
              {SumRow("Tạm tính", EmailFormat.Money(order.Subtotal))}
              {SumRow("Phí vận chuyển", EmailFormat.Money(order.ShippingFee))}
              {(order.Discount > 0 ? SumRow("Giảm giá", "−" + EmailFormat.Money(order.Discount)) : "")}
              <tr>
                <td style='padding-top:10px;border-top:2px solid #1f2937;font-size:16px;font-weight:bold'>Tổng cộng</td>
                <td align='right' style='padding-top:10px;border-top:2px solid #1f2937;font-size:20px;font-weight:bold;color:#c44f10;white-space:nowrap'>{EmailFormat.Money(order.Total)}</td>
              </tr>
            </table>
            """;

        var info = InfoRow("Họ tên", order.CustomerName)
                 + InfoRow("Điện thoại", order.CustomerPhone)
                 + InfoRow("Email", order.CustomerEmail)
                 + InfoRow("Công ty", order.CustomerCompany)
                 + InfoRow("Địa chỉ", order.Address)
                 + InfoRow("Incoterms", order.Incoterms)
                 + InfoRow("Ghi chú", order.Notes);

        var body = $"""
            <p style='margin:0 0 16px'>{intro}</p>
            {CodeBox(order)}
            <table {Table}>{rows}</table>
            <div style='margin-top:12px'>{summary}</div>
            <div style='margin-top:22px;padding:14px 16px;background:#f8fafc;border-radius:8px'>
              <div style='font-weight:bold;margin-bottom:6px'>Thông tin nhận hàng và liên hệ</div>
              <table {Table}>{info}</table>
            </div>
            """;

        return Layout(heading, body);
    }

    public static string StatusChanged(Order order)
    {
        var notes = string.IsNullOrWhiteSpace(order.SalesNotes) ? "" : $"""
            <div style='padding:12px 16px;background:#f8fafc;border-left:4px solid #ea6a1a'><b>Ghi chú:</b><br>{E(order.SalesNotes).Replace("\n", "<br>")}</div>
            """;

        var body = $"""
            <p style='margin:0 0 16px'>Xin chào <b>{E(order.CustomerName)}</b>,<br>Đơn hàng của bạn vừa được cập nhật trạng thái.</p>
            {CodeBox(order)}
            {notes}
            """;

        return Layout("Cập nhật đơn hàng", body);
    }

    private static string CodeBox(Order order) => $"""
        <table {Table}>
          <tr>
            <td style='padding:12px 16px;background:#fff7ed'>
              <div style='font-size:12px;color:#64748b'>Mã đơn</div>
              <div style='font-weight:bold;color:#c44f10'>{E(order.OrderNumber)}</div>
            </td>
            <td align='right' style='padding:12px 16px;background:#fff7ed'>
              <div style='font-size:12px;color:#64748b'>Trạng thái</div>
              <div style='font-weight:bold'>{E(EmailFormat.Status(order.Status))}</div>
            </td>
          </tr>
        </table>
        """;

    private static string SumRow(string label, string value) =>
        $"<tr><td style='padding:4px 0;color:#64748b'>{label}</td><td align='right' style='padding:4px 0;white-space:nowrap'>{value}</td></tr>";

    // Ô nào khách không nhập thì không hiện
    private static string InfoRow(string label, string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? ""
            : $"<tr><td valign='top' style='padding:3px 8px 3px 0;width:95px;color:#64748b'>{label}</td><td style='padding:3px 0'>{E(value).Replace("\n", "<br>")}</td></tr>";

    private static string Layout(string heading, string body) => $"""
        <!doctype html>
        <html>
        <head><meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'></head>
        <body style='margin:0;padding:20px 10px;background:#f3f5f7;font-family:Arial,sans-serif;font-size:14px;line-height:1.55;color:#1f2937'>
          <div style='max-width:600px;margin:0 auto;background:#ffffff;border:1px solid #e5e7eb;border-radius:12px;overflow:hidden'>
            <div style='padding:20px 24px;background:#ea6a1a;color:#ffffff'>
              <div style='font-size:11px;font-weight:bold'>VIETCOLD CHAIN (VCC)</div>
              <div style='margin-top:4px;font-size:20px;font-weight:bold'>{heading}</div>
            </div>
            <div style='padding:22px 24px'>{body}</div>
            <div style='padding:14px 24px;background:#f8fafc;border-top:1px solid #e5e7eb;font-size:12px;color:#64748b'>
              Hotline: <b>0963.543.039</b> · Email: hello@vietcoldchain.vn
            </div>
          </div>
        </body>
        </html>
        """;
}   