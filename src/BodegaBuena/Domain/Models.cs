namespace BodegaBuena.Domain;

public sealed class Category
{
    public int Id { get; set; }
    public int Index { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "package";
    public int SlotLimit { get; set; } = 12;
}

public enum Availability { Available, LowStock, Sold }

public sealed class Item
{
    public int Id { get; set; }
    public int CategoryIndex { get; set; }
    public int SlotIndex { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public string Unit { get; set; } = "pc";
    public int Quantity { get; set; }
    public int LowStockLevel { get; set; } = 5;
    public string Description { get; set; } = "";
    public string? ImagePath { get; set; }
    public string? Icon { get; set; }

    public bool IsSold => Quantity <= 0;

    public Availability Availability =>
        Quantity <= 0 ? Availability.Sold
        : Quantity <= LowStockLevel ? Availability.LowStock
        : Availability.Available;

    public Item Clone() => (Item)MemberwiseClone();
}

public sealed class CartLine
{
    public int ItemId { get; set; }
    public int CategoryIndex { get; set; }
    public int SlotIndex { get; set; }
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "pc";
    public decimal UnitPrice { get; set; }
    public int Qty { get; set; }
    public decimal LineTotal => UnitPrice * Qty;
}

public sealed class OrderLine
{
    public int ItemId { get; set; }
    public string ItemName { get; set; } = "";
    public string CategoryCode { get; set; } = "";
    public int Qty { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => UnitPrice * Qty;
}

public sealed class Order
{
    public int Id { get; set; }
    public string OrderNo { get; set; } = "";
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string ContactNo { get; set; } = "";
    public string Address { get; set; } = "";
    public string PaymentMethod { get; set; } = "";
    public string Status { get; set; } = "Placed";
    public DateTime OrderDate { get; set; }
    public decimal Total { get; set; }
    public OrderLine[] Lines { get; set; } = Array.Empty<OrderLine>();
}

public sealed record MonthlySale(int Year, int Month, int OrderCount, int UnitsSold, decimal Total)
{
    public string Label => new DateTime(Year, Month, 1).ToString("MMM yyyy");
}

public sealed record TopSeller(int ItemId, string Name, string CategoryCode, int UnitsSold, decimal Revenue);
