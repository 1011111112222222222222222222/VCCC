using VCC.Contracts.Sales;
using VCC.Domain.Sales;

namespace VCC.Application.Sales;

public static class OrderMapper
{
    public static OrderDto ToDto(Order o) => new()
    {
        Id = o.Id, OrderNumber = o.OrderNumber, OrderType = o.OrderType, Status = o.Status,
        CustomerName = o.CustomerName, CustomerEmail = o.CustomerEmail, CustomerPhone = o.CustomerPhone,
        CustomerCompany = o.CustomerCompany, CustomerTaxId = o.CustomerTaxId, CustomerCountry = o.CustomerCountry,
        Address = o.Address, Incoterms = o.Incoterms, Notes = o.Notes, SalesNotes = o.SalesNotes,
        Subtotal = o.Subtotal, ShippingFee = o.ShippingFee, Discount = o.Discount, Total = o.Total,
        PaymentMethod = o.PaymentMethod, PaymentStatus = o.PaymentStatus, UserId = o.UserId,
        CreatedAt = o.CreatedAt, UpdatedAt = o.UpdatedAt,
        Items = o.Items.Select(i => new OrderItemDto
        {
            Id = i.Id, ProductId = i.ProductId, ProductTitleVi = i.ProductTitleVi, ProductTitleEn = i.ProductTitleEn,
            OptionLabel = i.OptionLabel, Packaging = i.Packaging, Unit = i.Unit, Quantity = i.Quantity, Price = i.Price, CustomNotes = i.CustomNotes
        }).ToList()
    };
}
