using BodegaBuena.Domain;
using BodegaBuena.Services;
using BodegaBuena.Structures;
using Microsoft.AspNetCore.Mvc;

namespace BodegaBuena.Controllers;

public sealed class ShelfView
{
    public required Category Category { get; init; }
    public required Item[] Items { get; init; }
    public int Capacity => ShopCatalog.SlotCapacity;
}

public sealed class ShopIndexModel
{
    public required ShelfView[] Shelves { get; init; }
    public string? Query { get; init; }
    public Item[]? Results { get; init; }
    public required ShopCatalog Catalog { get; init; }
    public string Sort { get; init; } = "slot";
}

public sealed class ItemModel
{
    public required Item Item { get; init; }
    public required Category Category { get; init; }
    public int InCart { get; init; }
    public required Item[] Neighbors { get; init; }
}

[Route("")]
public sealed class ShopController : Controller
{
    private readonly ShopService _shop;
    public ShopController(ShopService shop) => _shop = shop;

    [HttpGet("")]
    public IActionResult Index(string? q, string? sort)
    {
        var catalog = _shop.Catalog;
        var shelves = new ShelfView[ShopCatalog.CategoryCount];
        for (int c = 0; c < ShopCatalog.CategoryCount; c++)
            shelves[c] = new ShelfView { Category = catalog.GetCategory(c), Items = catalog.TraverseCategory(c) };

        Item[]? results = null;
        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            if (q.Length > 60) q = q[..60];
            results = catalog.Search(q);
            results = sort switch
            {
                "price-asc" => results.OrderBy(i => i.Price).ToArray(),
                "price-desc" => results.OrderByDescending(i => i.Price).ToArray(),
                "name" => results.OrderBy(i => i.Name).ToArray(),
                _ => results,
            };
        }
        return View(new ShopIndexModel { Shelves = shelves, Query = q, Results = results, Catalog = catalog, Sort = sort ?? "slot" });
    }

    [HttpGet("shelf/{code}")]
    public IActionResult Shelf(string code)
    {
        int c = _shop.Catalog.IndexOfCategoryCode(code);
        if (c < 0) return NotFound();
        return View(new ShelfView { Category = _shop.Catalog.GetCategory(c), Items = _shop.Catalog.TraverseCategory(c) });
    }

    [HttpGet("item/{c:int}/{i:int}")]
    public IActionResult Item(int c, int i, [FromServices] Infrastructure.CartSession cart)
    {
        if (c < 0 || c >= ShopCatalog.CategoryCount || i < 0 || i >= ShopCatalog.SlotCapacity) return NotFound();
        var item = _shop.Catalog.Get(c, i);
        if (item == null) return NotFound();
        var current = cart.Load();
        int idx = current.IndexOf(item.Id);
        return View(new ItemModel
        {
            Item = item,
            Category = _shop.Catalog.GetCategory(c),
            InCart = idx >= 0 ? current.Get(idx)!.Qty : 0,
            Neighbors = _shop.Catalog.TraverseCategory(c).Where(x => x.Id != item.Id).Take(4).ToArray(),
        });
    }
}
