using BodegaBuena.Domain;
using BodegaBuena.Structures;

namespace BodegaBuena.Tests;

public class ShopCatalogTests
{
    private static Item NewItem(int id, string name, int qty = 10) =>
        new() { Id = id, Name = name, Price = 100, Quantity = qty, LowStockLevel = 3 };

    [Fact]
    public void Catalog_has_8_categories_with_12_slots_each()
    {
        var shop = new ShopCatalog();
        Assert.Equal(8, ShopCatalog.CategoryCount);
        Assert.Equal(12, ShopCatalog.SlotCapacity);
        for (int c = 0; c < 8; c++)
        {
            Assert.Equal($"shelf-{c + 1}", shop.GetCategory(c).Code);
            Assert.Equal(0, shop.CountIn(c));
            Assert.Null(shop.Get(c, 11));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => shop.Get(8, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => shop.Get(0, 12));
    }

    [Fact]
    public void Insert_places_items_in_next_free_slot_and_access_by_index_works()
    {
        var shop = new ShopCatalog();
        Assert.Equal(0, shop.Insert(1, NewItem(1, "Christmas Ham")));
        Assert.Equal(1, shop.Insert(1, NewItem(2, "Embutido")));
        Assert.Equal(0, shop.Insert(3, NewItem(3, "Queso de Bola")));

        Assert.Equal("Christmas Ham", shop.Get(1, 0)!.Name);
        Assert.Equal("Embutido", shop.Get(1, 1)!.Name);
        Assert.Equal("Queso de Bola", shop.Get(3, 0)!.Name);
        Assert.Equal(1, shop.Get(1, 1)!.CategoryIndex);
        Assert.Equal(1, shop.Get(1, 1)!.SlotIndex);
        Assert.Equal(2, shop.CountIn(1));
        Assert.Equal(3, shop.TotalItems);
    }

    [Fact]
    public void Inserting_a_13th_item_throws_shelf_full()
    {
        var shop = new ShopCatalog();
        for (int i = 0; i < 12; i++) shop.Insert(0, NewItem(i + 1, $"Pasta {i}"));
        Assert.True(shop.IsShelfFull(0));
        Assert.Equal(0, shop.FreeSlots(0));
        var ex = Assert.Throws<ShelfFullException>(() => shop.Insert(0, NewItem(99, "Overflow")));
        Assert.Contains("Category 1", ex.Message);
        Assert.Equal(12, shop.CountIn(0));
        Assert.Equal(0, shop.Insert(1, NewItem(100, "Other shelf ok")));
    }

    [Fact]
    public void Delete_shifts_remaining_items_left_and_reports_shifted()
    {
        var shop = new ShopCatalog();
        for (int i = 0; i < 5; i++) shop.Insert(2, NewItem(i + 1, $"Fruit {i}"));
        var removed = shop.Delete(2, 1, out var shifted);

        Assert.Equal("Fruit 1", removed.Name);
        Assert.Equal(4, shop.CountIn(2));
        Assert.Equal(3, shifted.Length);
        Assert.Equal(new[] { "Fruit 0", "Fruit 2", "Fruit 3", "Fruit 4" }, shop.TraverseCategory(2).Select(x => x.Name));
        for (int i = 0; i < 4; i++) Assert.Equal(i, shop.Get(2, i)!.SlotIndex);
        Assert.Null(shop.Get(2, 4));

        shop.Delete(2, 3);
        shop.Delete(2, 0);
        Assert.Equal(new[] { "Fruit 2", "Fruit 3" }, shop.TraverseCategory(2).Select(x => x.Name));
        Assert.Throws<ArgumentOutOfRangeException>(() => shop.Delete(2, 5));
    }

    [Fact]
    public void Update_changes_item_in_place()
    {
        var shop = new ShopCatalog();
        shop.Insert(0, NewItem(1, "Spaghetti", qty: 1));
        shop.Update(0, 0, it => it.Quantity -= 1);
        Assert.True(shop.Get(0, 0)!.IsSold);
        Assert.Equal(Availability.Sold, shop.Get(0, 0)!.Availability);
        shop.Update(0, 0, it => it.Quantity += 2);
        Assert.Equal(Availability.LowStock, shop.Get(0, 0)!.Availability);
        Assert.Throws<InvalidOperationException>(() => shop.Update(0, 5, _ => { }));
    }

    [Fact]
    public void Traverse_and_search_scan_every_shelf()
    {
        var shop = new ShopCatalog();
        shop.Insert(0, NewItem(1, "Spaghetti"));
        shop.Insert(7, NewItem(2, "Spaghetti Sauce"));
        shop.Insert(1, NewItem(3, "Christmas Ham"));

        Assert.Equal(new[] { 1, 3, 2 }, shop.TraverseAll().Select(x => x.Id));
        Assert.Equal(new[] { 1, 2 }, shop.Search("spaghetti").Select(x => x.Id));
        Assert.Empty(shop.Search("lechon"));
        Assert.True(shop.TryFind(2, out var c, out var i));
        Assert.Equal((7, 0), (c, i));
        Assert.False(shop.TryFind(42, out _, out _));
        Assert.NotNull(shop.FindByName("christmas ham"));
    }
}

public class CartTests
{
    private static CartLine Line(int id, int qty, decimal price = 50) =>
        new() { ItemId = id, Name = $"Item {id}", UnitPrice = price, Qty = qty };

    [Fact]
    public void Add_merges_duplicates_instead_of_adding_rows()
    {
        var cart = new Cart(5);
        cart.Add(Line(1, 2));
        cart.Add(Line(1, 3));
        Assert.Equal(1, cart.Count);
        Assert.Equal(5, cart.Get(0)!.Qty);
    }

    [Fact]
    public void Full_cart_rejects_new_items_but_accepts_existing()
    {
        var cart = new Cart(2);
        cart.Add(Line(1, 1));
        cart.Add(Line(2, 1));
        Assert.True(cart.IsFull);
        Assert.Throws<CartFullException>(() => cart.Add(Line(3, 1)));
        cart.Add(Line(2, 1));
        Assert.Equal(2, cart.Get(1)!.Qty);
    }

    [Fact]
    public void Invalid_entries_are_rejected()
    {
        var cart = new Cart();
        Assert.Throws<ArgumentException>(() => cart.Add(Line(1, 0)));
        Assert.Throws<ArgumentException>(() => cart.Add(Line(0, 1)));
        Assert.Throws<InvalidOperationException>(() => cart.ChangeQuantity(9, 1));
    }

    [Fact]
    public void Remove_shifts_left_and_totals_are_correct()
    {
        var cart = new Cart();
        cart.Add(Line(1, 2, 120));
        cart.Add(Line(2, 1, 850));
        cart.Add(Line(3, 3, 30));
        Assert.Equal(1180m, cart.Total);
        Assert.Equal(6, cart.TotalUnits);

        Assert.True(cart.Remove(2));
        Assert.Equal(new[] { 1, 3 }, cart.Lines().Select(l => l.ItemId));
        Assert.Equal(330m, cart.Total);

        cart.ChangeQuantity(3, 0);
        Assert.Equal(1, cart.Count);
        cart.ChangeQuantity(1, 5);
        Assert.Equal(600m, cart.Total);
    }
}

public class OrderBookTests
{
    private static Order MakeOrder(string no, DateTime when, params (int id, string name, int qty, decimal price)[] lines)
    {
        var ls = lines.Select(l => new OrderLine { ItemId = l.id, ItemName = l.name, Qty = l.qty, UnitPrice = l.price }).ToArray();
        return new Order { OrderNo = no, OrderDate = when, ContactNo = "0917 123 4567", Lines = ls, Total = ls.Sum(x => x.LineTotal) };
    }

    [Fact]
    public void Monthly_sales_group_by_year_and_month()
    {
        var book = new OrderBook(2);
        book.Append(MakeOrder("A", new DateTime(2026, 11, 3), (1, "Ham", 1, 850)));
        book.Append(MakeOrder("B", new DateTime(2026, 12, 1), (1, "Ham", 2, 850), (2, "Spaghetti", 3, 120)));
        book.Append(MakeOrder("C", new DateTime(2026, 12, 20), (2, "Spaghetti", 1, 120)));
        book.Append(MakeOrder("D", new DateTime(2025, 12, 24), (3, "Queso", 1, 400)));

        Assert.True(book.Capacity >= 4);
        var months = book.MonthlySales();
        Assert.Equal(3, months.Length);
        Assert.Equal((2026, 12), (months[0].Year, months[0].Month));
        Assert.Equal(2, months[0].OrderCount);
        Assert.Equal(1700m + 360m + 120m, months[0].Total);
        Assert.Equal(6, months[0].UnitsSold);
        Assert.Equal(850m, months[1].Total);
        Assert.Equal((2025, 12), (months[2].Year, months[2].Month));
        Assert.Equal(3430m, book.TotalSales);
    }

    [Fact]
    public void Top_sellers_rank_by_units()
    {
        var book = new OrderBook();
        book.Append(MakeOrder("A", DateTime.Now, (1, "Ham", 1, 850), (2, "Spaghetti", 4, 120)));
        book.Append(MakeOrder("B", DateTime.Now, (1, "Ham", 2, 850)));
        var top = book.TopSellers(5);
        Assert.Equal("Spaghetti", top[0].Name);
        Assert.Equal(4, top[0].UnitsSold);
        Assert.Equal("Ham", top[1].Name);
        Assert.Equal(2550m, top[1].Revenue);
    }

    [Fact]
    public void Customer_history_matches_contact_ignoring_formatting()
    {
        var book = new OrderBook();
        book.Append(MakeOrder("A", DateTime.Now, (1, "Ham", 1, 850)));
        Assert.Single(book.ByContact("+63 917-123-4567"));
        Assert.Empty(book.ByContact("09990000000"));
        Assert.NotNull(book.FindByNumber("a"));
    }
}
