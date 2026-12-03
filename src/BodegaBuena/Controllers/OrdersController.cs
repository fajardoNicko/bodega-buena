using BodegaBuena.Domain;
using BodegaBuena.Infrastructure;
using BodegaBuena.Services;
using Microsoft.AspNetCore.Mvc;

namespace BodegaBuena.Controllers;

public sealed class ReceiptModel
{
    public required Order Order { get; init; }
    public bool JustPlaced { get; init; }
}

public sealed class HistoryModel
{
    public string? Contact { get; init; }
    public Order[] Orders { get; init; } = Array.Empty<Order>();
    public Order[] SessionOrders { get; init; } = Array.Empty<Order>();
}

public sealed class OrdersController : Controller
{
    private readonly ShopService _shop;
    private readonly CartSession _session;

    public OrdersController(ShopService shop, CartSession session)
    {
        _shop = shop;
        _session = session;
    }

    [HttpGet("order/{orderNo}")]
    public IActionResult Receipt(string orderNo, bool placed = false)
    {
        var order = _shop.Orders.FindByNumber(orderNo);
        if (order == null) return NotFound();
        bool mine = _session.MyOrders.Contains(order.OrderNo, StringComparer.OrdinalIgnoreCase);
        bool admin = User.Identity?.IsAuthenticated == true;
        if (!mine && !admin) return RedirectToAction(nameof(History), new { contact = (string?)null });
        return View(new ReceiptModel { Order = order, JustPlaced = placed && mine });
    }

    [HttpGet("orders")]
    public IActionResult History(string? contact)
    {
        var sessionOrders = _session.MyOrders.Select(no => _shop.Orders.FindByNumber(no)).Where(o => o != null).Cast<Order>().ToArray();
        if (string.IsNullOrWhiteSpace(contact))
            return View(new HistoryModel { SessionOrders = sessionOrders });
        var found = _shop.Orders.ByContact(contact);
        foreach (var o in found) _session.RememberOrder(o.OrderNo);
        return View(new HistoryModel { Contact = contact.Trim(), Orders = found, SessionOrders = sessionOrders });
    }
}

public sealed class ErrorController : Controller
{
    [Route("error/{code:int?}")]
    public IActionResult Index(int? code)
    {
        Response.StatusCode = code ?? 500;
        ViewData["Code"] = code ?? 500;
        return View("~/Views/Shared/Error.cshtml");
    }
}
