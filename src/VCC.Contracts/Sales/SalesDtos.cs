namespace VCC.Contracts.Sales;

public static class OrderTypes
{
    public const string B2BRfq = "B2B_RFQ";
    public const string B2CRetail = "B2C_RETAIL";
}

public static class OrderStatuses
{
    public static readonly string[] All = { "pending", "confirmed", "processing", "shipped", "completed", "cancelled" };
    public static readonly string[] Payment = { "unpaid", "paid", "refunded" };
}

public class OrderItemRequest
{
    public string ProductId { get; set; } = "";
    public string? OptionLabel { get; set; }
    public int Quantity { get; set; } = 1;
    public string? CustomNotes { get; set; }
}

public class CreateOrderRequest
{
    public string OrderType { get; set; } = OrderTypes.B2CRetail;
    public string CustomerName { get; set; } = "";
    public string? CustomerEmail { get; set; }
    public string CustomerPhone { get; set; } = "";
    public string? CustomerCompany { get; set; }
    public string? CustomerTaxId { get; set; }
    public string? CustomerCountry { get; set; } = "Vietnam";
    public string? Address { get; set; }
    public string? Incoterms { get; set; }
    public string? Notes { get; set; }
    /// <summary>cod | vietqr | bank_transfer</summary>
    public string? PaymentMethod { get; set; } = "cod";
    public List<OrderItemRequest> Items { get; set; } = new();
}

public class OrderItemDto
{
    public string Id { get; set; } = "";
    public string? ProductId { get; set; }
    public string ProductTitleVi { get; set; } = "";
    public string ProductTitleEn { get; set; } = "";
    public string? OptionLabel { get; set; }
    public string? Packaging { get; set; }
    public string? Unit { get; set; }
    public int Quantity { get; set; }
    public double Price { get; set; }
    public string? CustomNotes { get; set; }
    public double LineTotal => Price * Quantity;
}

public class OrderDto
{
    public string Id { get; set; } = "";
    public string OrderNumber { get; set; } = "";
    public string OrderType { get; set; } = "";
    public string Status { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string CustomerEmail { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    public string? CustomerCompany { get; set; }
    public string? CustomerTaxId { get; set; }
    public string? CustomerCountry { get; set; }
    public string? Address { get; set; }
    public string? Incoterms { get; set; }
    public string? Notes { get; set; }
    public string? SalesNotes { get; set; }
    public double Subtotal { get; set; }
    public double ShippingFee { get; set; }
    public double Discount { get; set; }
    public double Total { get; set; }
    public string? PaymentMethod { get; set; }
    public string PaymentStatus { get; set; } = "";
    public string? UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<OrderItemDto> Items { get; set; } = new();
}

public class OrderQuery
{
    public string? Status { get; set; }
    public string? OrderType { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class UpdateOrderRequest
{
    public string Status { get; set; } = "pending";
    public string PaymentStatus { get; set; } = "unpaid";
    public string? SalesNotes { get; set; }
    public double? Discount { get; set; }
}
