using System.Globalization;
using System.Text.Json;
using BodegaBuena.Domain;
using BodegaBuena.Structures;

namespace BodegaBuena.Infrastructure;

public sealed class ShopOptions
{
    public string[] PaymentMethods { get; set; } = Array.Empty<string>();
    public int CartCapacity { get; set; } = Cart.DefaultCapacity;
}

public sealed class CustomerInfo
{
    public string Name { get; set; } = "";
    public string ContactNo { get; set; } = "";
    public string Address { get; set; } = "";
    public bool IsComplete => Name.Trim().Length >= 2 && OrderBook.NormalizeContact(ContactNo).Length >= 7 && Address.Trim().Length >= 5;
}

public sealed class CartSession
{
    private const string CartKey = "cart";
    private const string CustomerKey = "customer";
    private const string LastOrdersKey = "my-orders";
    private readonly ISession _session;
    private readonly ShopOptions _options;

    public CartSession(IHttpContextAccessor http, ShopOptions options)
    {
        _session = http.HttpContext!.Session;
        _options = options;
    }

    public Cart Load()
    {
        var json = _session.GetString(CartKey);
        var lines = string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<CartLine[]>(json);
        return Cart.FromLines(lines, _options.CartCapacity);
    }

    public void Save(Cart cart) => _session.SetString(CartKey, JsonSerializer.Serialize(cart.Lines()));

    public CustomerInfo Customer
    {
        get
        {
            var json = _session.GetString(CustomerKey);
            return string.IsNullOrEmpty(json) ? new CustomerInfo() : JsonSerializer.Deserialize<CustomerInfo>(json) ?? new CustomerInfo();
        }
        set => _session.SetString(CustomerKey, JsonSerializer.Serialize(value));
    }

    public string[] MyOrders
    {
        get
        {
            var json = _session.GetString(LastOrdersKey);
            return string.IsNullOrEmpty(json) ? Array.Empty<string>() : JsonSerializer.Deserialize<string[]>(json) ?? Array.Empty<string>();
        }
    }

    public void RememberOrder(string orderNo)
    {
        var existing = MyOrders;
        var next = new string[Math.Min(existing.Length + 1, 20)];
        next[0] = orderNo;
        Array.Copy(existing, 0, next, 1, next.Length - 1);
        _session.SetString(LastOrdersKey, JsonSerializer.Serialize(next));
    }
}

public static class Fmt
{
    private static readonly CultureInfo Ph = CultureInfo.GetCultureInfo("en-PH");
    public static string Peso(decimal v) => "₱" + v.ToString("#,##0.00", Ph);
    public static string PesoShort(decimal v) => "₱" + v.ToString(v % 1 == 0 ? "#,##0" : "#,##0.00", Ph);
    public static string Date(DateTime d) => d.ToString("MMM d, yyyy · h:mm tt", Ph);

    public static string StockText(Item it) => it.Availability switch
    {
        Availability.Sold => "SOLD",
        Availability.LowStock => $"Only {it.Quantity} left",
        _ => $"{it.Quantity} in stock",
    };

    public static string StockBadge(Item it) => it.Availability switch
    {
        Availability.Sold => "badge badge-out",
        Availability.LowStock => "badge badge-low",
        _ => "badge badge-ok",
    };
}
