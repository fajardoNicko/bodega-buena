using System.Security.Claims;
using BodegaBuena.Domain;
using BodegaBuena.Services;
using BodegaBuena.Structures;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BodegaBuena.Controllers;

public sealed class DashboardModel
{
    public decimal TotalSales { get; init; }
    public int OrderCount { get; init; }
    public int ItemCount { get; init; }
    public int LowStock { get; init; }
    public int SoldOut { get; init; }
    public MonthlySale[] Months { get; init; } = Array.Empty<MonthlySale>();
    public TopSeller[] Top { get; init; } = Array.Empty<TopSeller>();
    public Order[] Recent { get; init; } = Array.Empty<Order>();
    public Item[] Attention { get; init; } = Array.Empty<Item>();
}

public sealed class InventoryModel
{
    public required ShelfView[] Shelves { get; init; }
    public (string When, string Item, int Change, string Reason)[] Log { get; init; } = Array.Empty<(string, string, int, string)>();
    public string Filter { get; init; } = "all";
}

public sealed class ItemFormModel
{
    public int? ItemId { get; set; }
    public int CategoryIndex { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public string Unit { get; set; } = "pc";
    public int Quantity { get; set; }
    public int LowStockLevel { get; set; } = 5;
    public string Description { get; set; } = "";
    public string? ImagePath { get; set; }
    public string? Icon { get; set; }
    public IFormFile? Image { get; set; }
    public string[] Errors { get; set; } = Array.Empty<string>();
    public Category[] Categories { get; set; } = Array.Empty<Category>();
    public int[] FreeSlots { get; set; } = Array.Empty<int>();
}

public sealed class SalesModel
{
    public MonthlySale[] Months { get; init; } = Array.Empty<MonthlySale>();
    public MonthlySale[] FromView { get; init; } = Array.Empty<MonthlySale>();
    public int? Year { get; init; }
    public int? Month { get; init; }
    public Order[] MonthOrders { get; init; } = Array.Empty<Order>();
    public TopSeller[] Top { get; init; } = Array.Empty<TopSeller>();
}

public sealed class OrdersAdminModel
{
    public string? Query { get; init; }
    public Order[] Orders { get; init; } = Array.Empty<Order>();
    public int Total { get; init; }
}

[Authorize]
[Route("admin")]
public sealed class AdminController : Controller
{
    private static readonly string[] AllowedImageTypes = { ".jpg", ".jpeg", ".png", ".webp" };
    private readonly ShopService _shop;
    private readonly IWebHostEnvironment _env;

    public AdminController(ShopService shop, IWebHostEnvironment env)
    {
        _shop = shop;
        _env = env;
    }

    [AllowAnonymous, HttpGet("login")]
    public IActionResult Login(string? returnUrl) => View(model: returnUrl);

    [AllowAnonymous, HttpPost("login")]
    public async Task<IActionResult> Login(string username, string password, string? returnUrl, [FromServices] AdminAuth auth)
    {
        if (!auth.Verify(username, password))
        {
            ViewData["Error"] = "Mali ang username o password. Please try again.";
            ViewData["Username"] = username;
            return View(model: returnUrl);
        }
        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, username.Trim()), new Claim(ClaimTypes.Role, "Admin") },
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        TempData["Success"] = $"Welcome back, {username.Trim()}!";
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction(nameof(Dashboard));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Success"] = "You have been signed out.";
        return RedirectToAction("Index", "Shop");
    }

    [HttpGet("")]
    public IActionResult Dashboard()
    {
        var all = _shop.Catalog.TraverseAll();
        int low = 0, sold = 0;
        var attention = new List<Item>();
        foreach (var it in all)
        {
            if (it.Availability == Availability.Sold) { sold++; attention.Add(it); }
            else if (it.Availability == Availability.LowStock) { low++; attention.Add(it); }
        }
        return View(new DashboardModel
        {
            TotalSales = _shop.Orders.TotalSales,
            OrderCount = _shop.Orders.Count,
            ItemCount = all.Length,
            LowStock = low,
            SoldOut = sold,
            Months = _shop.Orders.MonthlySales().Take(12).Reverse().ToArray(),
            Top = _shop.Orders.TopSellers(5),
            Recent = _shop.Orders.Recent(6),
            Attention = attention.OrderBy(i => i.Quantity).ToArray(),
        });
    }

    [HttpGet("inventory")]
    public IActionResult Inventory(string? filter)
    {
        var shelves = new ShelfView[ShopCatalog.CategoryCount];
        for (int c = 0; c < ShopCatalog.CategoryCount; c++)
        {
            var items = _shop.Catalog.TraverseCategory(c);
            items = filter switch
            {
                "low" => items.Where(i => i.Availability == Availability.LowStock).ToArray(),
                "sold" => items.Where(i => i.IsSold).ToArray(),
                _ => items,
            };
            shelves[c] = new ShelfView { Category = _shop.Catalog.GetCategory(c), Items = items };
        }
        return View(new InventoryModel { Shelves = shelves, Log = _shop.RecentInventoryLog(20), Filter = filter ?? "all" });
    }

    [HttpPost("items/{id:int}/restock")]
    public IActionResult Restock(int id, int qty)
    {
        try
        {
            var it = _shop.Restock(id, qty);
            TempData["Success"] = $"Replenished {it.Name}: +{qty}, now {it.Quantity} {it.Unit} on the shelf.";
        }
        catch (ShopException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Inventory));
    }

    [HttpPost("items/{id:int}/remove")]
    public IActionResult Remove(int id)
    {
        try
        {
            var it = _shop.RemoveItem(id);
            TempData["Success"] = $"{it.Name} was removed from its shelf. Items after it moved one slot to the left.";
        }
        catch (ShopException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Inventory));
    }

    [HttpGet("items/new")]
    public IActionResult NewItem(int c = 0)
    {
        var model = new ItemFormModel { CategoryIndex = Math.Clamp(c, 0, ShopCatalog.CategoryCount - 1) };
        return View("ItemForm", Fill(model));
    }

    [HttpPost("items/new")]
    public async Task<IActionResult> NewItem(ItemFormModel form)
    {
        if (form.CategoryIndex < 0 || form.CategoryIndex >= ShopCatalog.CategoryCount)
            return View("ItemForm", Fill(form, "Please choose a shelf."));
        try
        {
            if (_shop.Catalog.IsShelfFull(form.CategoryIndex))
                throw new ShopException($"The {_shop.Catalog.GetCategory(form.CategoryIndex).Name} shelf is full (12 of 12). Remove an item first or choose another shelf.");
            var image = await SaveImage(form.Image);
            var item = _shop.AddItem(form.CategoryIndex, ToInput(form, image));
            TempData["Success"] = $"{item.Name} placed in shop[{item.CategoryIndex}][{item.SlotIndex}].";
            return RedirectToAction(nameof(Inventory));
        }
        catch (ShopException ex) { return View("ItemForm", Fill(form, ex.Problems)); }
    }

    [HttpGet("items/{id:int}/edit")]
    public IActionResult EditItem(int id)
    {
        var it = _shop.Catalog.FindById(id);
        if (it == null) return NotFound();
        return View("ItemForm", Fill(new ItemFormModel
        {
            ItemId = it.Id, CategoryIndex = it.CategoryIndex, Name = it.Name, Price = it.Price, Unit = it.Unit, Quantity = it.Quantity,
            LowStockLevel = it.LowStockLevel, Description = it.Description, ImagePath = it.ImagePath, Icon = it.Icon,
        }));
    }

    [HttpPost("items/{id:int}/edit")]
    public async Task<IActionResult> EditItem(int id, ItemFormModel form)
    {
        var it = _shop.Catalog.FindById(id);
        if (it == null) return NotFound();
        form.ItemId = id;
        form.CategoryIndex = it.CategoryIndex;
        try
        {
            var image = await SaveImage(form.Image);
            var updated = _shop.UpdateItem(id, ToInput(form, image));
            TempData["Success"] = $"{updated.Name} updated.";
            return RedirectToAction(nameof(Inventory));
        }
        catch (ShopException ex) { form.ImagePath = it.ImagePath; return View("ItemForm", Fill(form, ex.Problems)); }
    }

    [HttpGet("sales")]
    public IActionResult Sales(int? year, int? month)
    {
        var months = _shop.Orders.MonthlySales();
        if (year == null && months.Length > 0) { year = months[0].Year; month = months[0].Month; }
        return View(new SalesModel
        {
            Months = months,
            FromView = _shop.MonthlySalesFromView(),
            Year = year,
            Month = month,
            MonthOrders = year.HasValue && month.HasValue ? _shop.Orders.InMonth(year.Value, month.Value) : Array.Empty<Order>(),
            Top = _shop.Orders.TopSellers(10, year, month),
        });
    }

    [HttpGet("orders")]
    public IActionResult Orders(string? q)
    {
        var recent = _shop.Orders.Recent(_shop.Orders.Count);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            var digits = OrderBook.NormalizeContact(term);
            recent = recent.Where(o => o.OrderNo.Contains(term, StringComparison.OrdinalIgnoreCase)
                || o.CustomerName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (digits.Length >= 3 && o.ContactNo.Contains(digits))).ToArray();
        }
        return View(new OrdersAdminModel { Query = q, Orders = recent, Total = _shop.Orders.Count });
    }

    private ItemFormModel Fill(ItemFormModel m, params string[] errors)
    {
        m.Categories = _shop.Catalog.Categories();
        m.FreeSlots = Enumerable.Range(0, ShopCatalog.CategoryCount).Select(c => _shop.Catalog.FreeSlots(c)).ToArray();
        m.Errors = errors;
        return m;
    }

    private static ItemInput ToInput(ItemFormModel f, string? image) => new()
    {
        Name = f.Name ?? "", Price = f.Price, Unit = f.Unit ?? "", Quantity = f.Quantity, LowStockLevel = f.LowStockLevel,
        Description = f.Description ?? "", ImagePath = image, Icon = f.Icon,
    };

    private async Task<string?> SaveImage(IFormFile? file)
    {
        if (file == null || file.Length == 0) return null;
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedImageTypes.Contains(ext)) throw new ShopException("Image must be a JPG, PNG or WebP file.");
        if (file.Length > 2 * 1024 * 1024) throw new ShopException("Image must be 2 MB or smaller.");
        var dir = Path.Combine(_env.WebRootPath, "uploads");
        Directory.CreateDirectory(dir);
        var name = $"{Guid.NewGuid():N}{ext}";
        await using var stream = System.IO.File.Create(Path.Combine(dir, name));
        await file.CopyToAsync(stream);
        return $"/uploads/{name}";
    }
}
