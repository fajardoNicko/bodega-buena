using BodegaBuena.Data;
using BodegaBuena.Domain;
using BodegaBuena.Services;
using BodegaBuena.Structures;

namespace BodegaBuena.Tests;

public sealed class PersistenceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bodega-tests-" + Guid.NewGuid().ToString("N"));
    private readonly BodegaDb _db;
    private DateTime _now = new(2026, 12, 3, 10, 0, 0);
    private static readonly string[] Pay = { "Cash on Delivery (COD)", "GCash" };

    public PersistenceTests()
    {
        _db = new BodegaDb(Path.Combine(_dir, "bodega_buena.db"));
        _db.EnsureCreated("admin", "secret-pass");
    }

    private ShopService NewService() => new(_db, Pay, () => _now);

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, true); } catch {  }
    }

    private static CartLine LineFor(Item it, int qty) => new() { ItemId = it.Id, Name = it.Name, UnitPrice = it.Price, Qty = qty };

    private CheckoutRequest Req(params CartLine[] lines) => new()
    {
        CustomerName = "Juan dela Cruz", ContactNo = "0917 123 4567", Address = "123 Rizal St., Quezon City",
        PaymentMethod = "GCash", Lines = lines,
    };

    [Fact]
    public void Seed_builds_8_shelves_and_array_is_reconstructed_from_sqlite()
    {
        var svc = NewService();
        Assert.Equal("pasta-noodles", svc.Catalog.GetCategory(0).Code);
        Assert.Equal("Pasta & Noodles", svc.Catalog.GetCategory(0).Name);
        Assert.Equal("condiments-sauces", svc.Catalog.GetCategory(7).Code);
        Assert.Equal("Spaghetti", svc.Catalog.Get(0, 0)!.Name);
        Assert.Equal("Christmas Ham", svc.Catalog.Get(1, 0)!.Name);
        Assert.Equal(34, svc.Catalog.TotalItems);
    }

    [Fact]
    public void Checkout_reduces_inventory_calculates_total_and_survives_restart()
    {
        var svc = NewService();
        var ham = svc.Catalog.Get(1, 0)!;
        var spag = svc.Catalog.Get(0, 0)!;
        var order = svc.Checkout(Req(LineFor(ham, 2), LineFor(spag, 3)));

        Assert.Equal(2 * 850m + 3 * 120m, order.Total);
        Assert.StartsWith("BB-261203-", order.OrderNo);
        Assert.Equal(8, svc.Catalog.Get(1, 0)!.Quantity);
        Assert.Equal(21, svc.Catalog.Get(0, 0)!.Quantity);
        Assert.Equal(1, svc.Orders.Count);

        var restarted = NewService();
        Assert.Equal(8, restarted.Catalog.Get(1, 0)!.Quantity);
        Assert.Equal(21, restarted.Catalog.Get(0, 0)!.Quantity);
        Assert.Equal(1, restarted.Orders.Count);
        var reloaded = restarted.Orders.FindByNumber(order.OrderNo)!;
        Assert.Equal(2060m, reloaded.Total);
        Assert.Equal(2, reloaded.Lines.Length);
        Assert.Single(restarted.Orders.ByContact("09171234567"));
    }

    [Fact]
    public void Checkout_over_stock_is_rejected_and_changes_nothing()
    {
        var svc = NewService();
        var shanghai = svc.Catalog.Get(1, 4)!;
        var ex = Assert.Throws<ShopException>(() => svc.Checkout(Req(LineFor(shanghai, 4))));
        Assert.Contains("Only 3", ex.Message);
        Assert.Equal(3, svc.Catalog.Get(1, 4)!.Quantity);
        Assert.Equal(0, svc.Orders.Count);
        Assert.Equal(3, NewService().Catalog.Get(1, 4)!.Quantity);
    }

    [Fact]
    public void Item_becomes_sold_only_at_zero_and_restock_revives_it()
    {
        var svc = NewService();
        var puto = svc.Catalog.Get(4, 3)!;
        svc.Checkout(Req(LineFor(puto, 1)));
        Assert.False(svc.Catalog.Get(4, 3)!.IsSold);
        Assert.Equal(Availability.LowStock, svc.Catalog.Get(4, 3)!.Availability);
        svc.Checkout(Req(LineFor(puto, 1)));
        Assert.True(svc.Catalog.Get(4, 3)!.IsSold);
        Assert.Throws<ShopException>(() => svc.Checkout(Req(LineFor(puto, 1))));

        svc.Restock(puto.Id, 10);
        Assert.Equal(10, svc.Catalog.Get(4, 3)!.Quantity);
        Assert.Equal(10, NewService().Catalog.Get(4, 3)!.Quantity);
    }

    [Fact]
    public void Admin_insert_respects_shelf_capacity_and_delete_shift_persists()
    {
        var svc = NewService();

        for (int k = 0; k < 8; k++)
            svc.AddItem(0, new ItemInput { Name = $"Noodle {k}", Price = 50, Quantity = 5, Unit = "pack" });
        Assert.True(svc.Catalog.IsShelfFull(0));
        var ex = Assert.Throws<ShopException>(() => svc.AddItem(0, new ItemInput { Name = "One too many", Price = 50, Quantity = 1, Unit = "pc" }));
        Assert.Contains("full", ex.Message);
        Assert.Throws<ShopException>(() => svc.AddItem(1, new ItemInput { Name = "spaghetti", Price = 50, Quantity = 1, Unit = "pc" }));

        var macaroni = svc.Catalog.Get(0, 1)!;
        svc.RemoveItem(macaroni.Id);
        Assert.Equal(11, svc.Catalog.CountIn(0));
        Assert.Equal("Pancit Canton", svc.Catalog.Get(0, 1)!.Name);

        var restarted = NewService();
        Assert.Equal(11, restarted.Catalog.CountIn(0));
        Assert.Equal(svc.Catalog.TraverseCategory(0).Select(i => i.Name), restarted.Catalog.TraverseCategory(0).Select(i => i.Name));
        Assert.Null(restarted.Catalog.FindById(macaroni.Id));
    }

    [Fact]
    public void Removing_an_item_with_order_history_keeps_the_order()
    {
        var svc = NewService();
        var mac = svc.Catalog.Get(0, 1)!;
        var order = svc.Checkout(Req(LineFor(mac, 1)));
        svc.RemoveItem(mac.Id);
        var restarted = NewService();
        Assert.Equal("Macaroni", restarted.Orders.FindByNumber(order.OrderNo)!.Lines[0].ItemName);
    }

    [Fact]
    public void Monthly_sales_from_array_match_sql_view()
    {
        var svc = NewService();
        var ham = svc.Catalog.Get(1, 0)!;
        var grapes = svc.Catalog.Get(2, 1)!;
        _now = new DateTime(2026, 11, 28, 9, 0, 0);
        svc.Checkout(Req(LineFor(ham, 1)));
        _now = new DateTime(2026, 12, 2, 9, 0, 0);
        svc.Checkout(Req(LineFor(ham, 1), LineFor(grapes, 2)));
        _now = new DateTime(2026, 12, 3, 9, 0, 0);
        svc.Checkout(Req(LineFor(grapes, 1)));

        var fromArray = svc.Orders.MonthlySales();
        var fromView = svc.MonthlySalesFromView();
        Assert.Equal(2, fromArray.Length);
        Assert.Equal(1390m, fromArray[0].Total);
        Assert.Equal(850m, fromArray[1].Total);
        for (int k = 0; k < fromArray.Length; k++)
        {
            Assert.Equal((fromArray[k].Year, fromArray[k].Month), (fromView[k].Year, fromView[k].Month));
            Assert.Equal(fromArray[k].Total, fromView[k].Total);
            Assert.Equal(fromArray[k].OrderCount, fromView[k].OrderCount);
        }

        var top = svc.Orders.TopSellers(3);
        Assert.Equal("Grapes", top[0].Name);
        Assert.Equal(3, top[0].UnitsSold);
    }

    [Fact]
    public void Every_seeded_item_has_its_own_icon_and_admin_can_choose_one()
    {
        var svc = NewService();
        Assert.All(svc.Catalog.TraverseAll(), it => Assert.False(string.IsNullOrEmpty(it.Icon)));
        Assert.Equal("ham", svc.Catalog.Get(1, 0)!.Icon);
        var added = svc.AddItem(2, new ItemInput { Name = "Mangga", Price = 60, Quantity = 5, Unit = "pc", Icon = "cherry" });
        Assert.Equal("cherry", NewService().Catalog.FindById(added.Id)!.Icon);
        Assert.Throws<ShopException>(() => svc.AddItem(2, new ItemInput { Name = "Bad icon", Price = 1, Quantity = 1, Unit = "pc", Icon = "not-an-icon" }));
    }

    [Fact]
    public void Databases_with_old_NB_codes_and_no_icons_are_upgraded()
    {
        var svc = NewService();
        var ham = svc.Catalog.Get(1, 0)!;
        svc.Checkout(Req(LineFor(ham, 1)));
        using (var conn = _db.Open())
        {
            BodegaDb.Exec(conn, null, "UPDATE categories SET code = 'NB' || (array_index + 1)");
            BodegaDb.Exec(conn, null, "UPDATE order_items SET category_code = 'NB2'");
            BodegaDb.Exec(conn, null, "UPDATE items SET icon = NULL");
        }
        _db.EnsureCreated("admin", "secret-pass");
        var upgraded = NewService();
        Assert.Equal("meats", upgraded.Catalog.GetCategory(1).Code);
        Assert.Equal("ham", upgraded.Catalog.Get(1, 0)!.Icon);
        Assert.Equal("meats", upgraded.Orders.Get(0).Lines[0].CategoryCode);
        Assert.Equal("Meats", upgraded.Catalog.CategoryNameForCode("meats"));
    }

    [Fact]
    public void Admin_password_is_stored_as_bcrypt_hash()
    {
        using var conn = _db.Open();
        var hash = BodegaDb.Scalar<string>(conn, null, "SELECT password_hash FROM admins WHERE username='admin'");
        Assert.StartsWith("$2", hash);
        Assert.NotEqual("secret-pass", hash);
        Assert.True(BCrypt.Net.BCrypt.Verify("secret-pass", hash));
        Assert.Equal(1L, BodegaDb.Scalar<long>(conn, null, "PRAGMA foreign_keys"));
    }
}
