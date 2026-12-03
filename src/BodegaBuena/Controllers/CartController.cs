using BodegaBuena.Domain;
using BodegaBuena.Infrastructure;
using BodegaBuena.Services;
using BodegaBuena.Structures;
using Microsoft.AspNetCore.Mvc;

namespace BodegaBuena.Controllers;

public sealed class CartModel
{
    public required CartLine[] Lines { get; init; }
    public required Cart Cart { get; init; }
    public required CustomerInfo Customer { get; init; }
    public required Dictionary<int, Item?> Stock { get; init; }
    public string[] Warnings { get; init; } = Array.Empty<string>();
}

public sealed class CheckoutModel
{
    public required CartLine[] Lines { get; init; }
    public decimal Total { get; init; }
    public required CustomerInfo Customer { get; init; }
    public required string[] PaymentMethods { get; init; }
    public string? SelectedPayment { get; init; }
    public string[] Problems { get; init; } = Array.Empty<string>();
}

public sealed class CustomerForm
{
    public string Name { get; set; } = "";
    public string ContactNo { get; set; } = "";
    public string Address { get; set; } = "";
}

public sealed class CartController : Controller
{
    private readonly ShopService _shop;
    private readonly CartSession _session;

    public CartController(ShopService shop, CartSession session)
    {
        _shop = shop;
        _session = session;
    }

    [HttpGet("cart")]
    public IActionResult Index()
    {
        var cart = _session.Load();
        var warnings = Reconcile(cart);
        _session.Save(cart);
        var stock = new Dictionary<int, Item?>();
        foreach (var l in cart.Lines()) stock[l.ItemId] = _shop.Catalog.FindById(l.ItemId);
        return View(new CartModel { Lines = cart.Lines(), Cart = cart, Customer = _session.Customer, Stock = stock, Warnings = warnings });
    }

    [HttpPost("cart/add")]
    public IActionResult Add(int c, int i, int qty = 1, string? returnUrl = null)
    {
        var error = TryAdd(c, i, qty, out var item);
        if (error != null) TempData["Error"] = error;
        else TempData["Success"] = $"Salamat! {qty} × {item!.Name} added to your cart.";
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Shop");
    }

    [HttpPost("cart/buy")]
    public IActionResult Buy(int c, int i, int qty = 1)
    {
        var error = TryAdd(c, i, qty, out _);
        if (error != null)
        {
            TempData["Error"] = error;
            return Redirect($"/item/{c}/{i}");
        }
        return _session.Customer.IsComplete ? RedirectToAction(nameof(Checkout)) : RedirectToAction(nameof(Index));
    }

    [HttpPost("cart/update")]
    public IActionResult Update(int itemId, int qty)
    {
        var cart = _session.Load();
        if (cart.IndexOf(itemId) < 0) { TempData["Error"] = "That item is not in your cart."; return RedirectToAction(nameof(Index)); }
        var item = _shop.Catalog.FindById(itemId);
        if (qty > 0 && item != null && qty > item.Quantity)
        {
            TempData["Error"] = item.IsSold ? $"{item.Name} is SOLD out." : $"Only {item.Quantity} {item.Unit} of {item.Name} left.";
            return RedirectToAction(nameof(Index));
        }
        if (qty > 999) qty = 999;
        cart.ChangeQuantity(itemId, qty);
        _session.Save(cart);
        TempData["Success"] = qty <= 0 ? "Item removed from your cart." : "Quantity updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("cart/remove")]
    public IActionResult Remove(int itemId)
    {
        var cart = _session.Load();
        if (cart.Remove(itemId)) TempData["Success"] = "Item removed from your cart.";
        _session.Save(cart);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("cart/clear")]
    public IActionResult Clear()
    {
        var cart = _session.Load();
        cart.Clear();
        _session.Save(cart);
        TempData["Success"] = "Your cart is empty again.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("cart/customer")]
    public IActionResult Customer(CustomerForm form)
    {
        var info = new CustomerInfo
        {
            Name = (form.Name ?? "").Trim(),
            ContactNo = (form.ContactNo ?? "").Trim(),
            Address = (form.Address ?? "").Trim(),
        };
        _session.Customer = info;
        if (!info.IsComplete)
        {
            TempData["Error"] = "Please complete your name, a valid contact number and your delivery address.";
            return RedirectToAction(nameof(Index));
        }
        if (_session.Load().IsEmpty)
        {
            TempData["Error"] = "Your cart is empty. Add something from the shelves first.";
            return RedirectToAction(nameof(Index));
        }
        return RedirectToAction(nameof(Checkout));
    }

    [HttpGet("checkout")]
    public IActionResult Checkout()
    {
        var cart = _session.Load();
        if (cart.IsEmpty) { TempData["Error"] = "Your cart is empty. Add something from the shelves first."; return RedirectToAction(nameof(Index)); }
        if (!_session.Customer.IsComplete) { TempData["Error"] = "Tell us who the order is for before checking out."; return RedirectToAction(nameof(Index)); }
        var warnings = Reconcile(cart);
        _session.Save(cart);
        return View(new CheckoutModel
        {
            Lines = cart.Lines(), Total = cart.Total, Customer = _session.Customer,
            PaymentMethods = _shop.PaymentMethods, Problems = warnings,
        });
    }

    [HttpPost("checkout")]
    public IActionResult PlaceOrder(string? paymentMethod)
    {
        var cart = _session.Load();
        var customer = _session.Customer;
        try
        {
            var order = _shop.Checkout(new CheckoutRequest
            {
                CustomerName = customer.Name, ContactNo = customer.ContactNo, Address = customer.Address,
                PaymentMethod = paymentMethod ?? "", Lines = cart.Lines(),
            });
            cart.Clear();
            _session.Save(cart);
            _session.RememberOrder(order.OrderNo);
            return Redirect($"/order/{order.OrderNo}?placed=true");
        }
        catch (ShopException ex)
        {
            var warnings = Reconcile(cart);
            _session.Save(cart);
            return View("Checkout", new CheckoutModel
            {
                Lines = cart.Lines(), Total = cart.Total, Customer = customer, PaymentMethods = _shop.PaymentMethods,
                SelectedPayment = paymentMethod, Problems = ex.Problems.Concat(warnings).Distinct().ToArray(),
            });
        }
    }

    private string? TryAdd(int c, int i, int qty, out Item? item)
    {
        item = null;
        if (c < 0 || c >= ShopCatalog.CategoryCount || i < 0 || i >= ShopCatalog.SlotCapacity) return "That shelf slot does not exist.";
        item = _shop.Catalog.Get(c, i);
        if (item == null) return "That slot is empty — the item may have been removed.";
        if (qty < 1 || qty > 999) return "Please choose a quantity of at least 1.";
        if (item.IsSold) return $"Pasensya na — {item.Name} is SOLD out.";
        var cart = _session.Load();
        int idx = cart.IndexOf(item.Id);
        int already = idx >= 0 ? cart.Get(idx)!.Qty : 0;
        if (already + qty > item.Quantity)
            return already > 0
                ? $"Only {item.Quantity} {item.Unit} of {item.Name} available and you already have {already} in your cart."
                : $"Only {item.Quantity} {item.Unit} of {item.Name} available.";
        try
        {
            cart.Add(new CartLine { ItemId = item.Id, CategoryIndex = c, SlotIndex = i, Name = item.Name, Unit = item.Unit, UnitPrice = item.Price, Qty = qty });
        }
        catch (CartFullException ex) { return ex.Message; }
        _session.Save(cart);
        return null;
    }

    private string[] Reconcile(Cart cart)
    {
        var warnings = new List<string>();
        foreach (var line in cart.Lines())
        {
            if (!_shop.Catalog.TryFind(line.ItemId, out int c, out int i))
            {
                cart.Remove(line.ItemId);
                warnings.Add($"{line.Name} was removed from the shop and taken out of your cart.");
                continue;
            }
            var item = _shop.Catalog.Get(c, i)!;
            line.CategoryIndex = c; line.SlotIndex = i; line.Name = item.Name; line.Unit = item.Unit;
            if (line.UnitPrice != item.Price)
            {
                warnings.Add($"The price of {item.Name} is now {Fmt.Peso(item.Price)}.");
                line.UnitPrice = item.Price;
            }
            if (item.IsSold) warnings.Add($"{item.Name} is now SOLD out — please remove it.");
            else if (line.Qty > item.Quantity) warnings.Add($"Only {item.Quantity} {item.Unit} of {item.Name} left — please lower the quantity.");
        }
        return warnings.ToArray();
    }
}
