using VCC.Domain.Common;

namespace VCC.Domain.Sales;

public class Order : IHasCreatedAt, IHasUpdatedAt
{
    public string Id { get; set; } = IdGenerator.NewId();
    public string OrderNumber { get; set; } = "";
    public string OrderType { get; set; } = "B2B_RFQ";
    public string Status { get; set; } = "pending";
    public string CustomerName { get; set; } = "";
    public string CustomerEmail { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    public string? CustomerCompany { get; set; }
    public string? CustomerTaxId { get; set; }
    public string? CustomerCountry { get; set; } = "Vietnam";
    public string? Address { get; set; }
    public string? Incoterms { get; set; }
    public string? Notes { get; set; }
    public string? SalesNotes { get; set; }
    public double Subtotal { get; set; }
    public double ShippingFee { get; set; }
    public double Discount { get; set; }
    public double Total { get; set; }
    public string? PaymentMethod { get; set; }
    public string PaymentStatus { get; set; } = "unpaid";
    public string? UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public List<OrderItem> Items { get; set; } = new();

    // ---- domain behaviour ----
    public void AddItem(OrderItem item) => Items.Add(item);

    /// <summary>Recomputes Subtotal/Total from the items, the shipping fee and the discount.</summary>
    public void Recalculate(double shippingFee)
    {
        Subtotal = Items.Sum(i => i.Price * i.Quantity);
        ShippingFee = shippingFee;
        Total = Subtotal + ShippingFee - Discount;
    }

    public void ApplyDiscount(double discount) { Discount = discount; Total = Subtotal + ShippingFee - Discount; }
}

public class OrderItem
{
    public string Id { get; set; } = IdGenerator.NewId();
    public string OrderId { get; set; } = "";
    public string? ProductId { get; set; }
    public string ProductTitleVi { get; set; } = "";
    public string ProductTitleEn { get; set; } = "";
    public string? OptionLabel { get; set; }
    public string? Packaging { get; set; }
    public string? Unit { get; set; }
    public int Quantity { get; set; } = 1;
    public double Price { get; set; }
    public string? CustomNotes { get; set; }

    public Order? Order { get; set; }
}
