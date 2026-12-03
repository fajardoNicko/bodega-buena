using System.Globalization;
using BodegaBuena.Data;
using BodegaBuena.Domain;
using BodegaBuena.Structures;
using Microsoft.Data.Sqlite;

namespace BodegaBuena.Services;

public sealed class ShopException : Exception
{
    public string[] Problems { get; }
    public ShopException(params string[] problems) : base(string.Join(" ", problems)) => Problems = problems;
}

public sealed class ItemInput
{
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public string Unit { get; set; } = "pc";
    public int Quantity { get; set; }
    public int LowStockLevel { get; set; } = 5;
    public string Description { get; set; } = "";
    public string? ImagePath { get; set; }
    public string? Icon { get; set; }
}

public sealed class CheckoutRequest
{
    public string CustomerName { get; set; } = "";
    public string ContactNo { get; set; } = "";
    public string Address { get; set; } = "";
    public string PaymentMethod { get; set; } = "";
    public CartLine[] Lines { get; set; } = Array.Empty<CartLine>();
}

public sealed class ShopService
{
    private readonly BodegaDb _db;
    private readonly Func<DateTime> _clock;
    private readonly object _sync = new();

    public ShopCatalog Catalog { get; } = new();
    public OrderBook Orders { get; } = new();
    public string[] PaymentMethods { get; }

    public ShopService(BodegaDb db, string[] paymentMethods, Func<DateTime>? clock = null)
    {
        _db = db;
        _clock = clock ?? (() => DateTime.Now);
        PaymentMethods = paymentMethods.Length > 0 ? paymentMethods : new[] { "Cash on Delivery (COD)", "GCash" };
        Load();
    }

    private string Stamp() => _clock().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public void Load()
    {
        lock (_sync)
        {
            Catalog.Clear();
            Orders.Clear();
            using var conn = _db.Open();

            var catIdToIndex = new Dictionary<long, int>();
            using (var cmd = BodegaDb.Command(conn, null, "SELECT category_id, code, name, icon, array_index, slot_limit FROM categories ORDER BY array_index"))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    int idx = r.GetInt32(4);
                    Catalog.SetCategory(idx, new Category { Id = r.GetInt32(0), Code = r.GetString(1), Name = r.GetString(2), Icon = r.GetString(3), SlotLimit = r.GetInt32(5) });
                    catIdToIndex[r.GetInt64(0)] = idx;
                }

            using (var cmd = BodegaDb.Command(conn, null,
                """
                SELECT i.item_id, i.category_id, i.slot_index, i.name, i.price, i.unit, i.quantity, i.low_stock_level, i.description, i.image_path, i.icon
                FROM items i JOIN categories c ON c.category_id = i.category_id
                WHERE i.is_active = 1 AND i.slot_index IS NOT NULL
                ORDER BY c.array_index, i.slot_index
                """))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    int c = catIdToIndex[r.GetInt64(1)];
                    var item = new Item
                    {
                        Id = r.GetInt32(0), Name = r.GetString(3), Price = r.GetDecimal(4), Unit = r.GetString(5),
                        Quantity = r.GetInt32(6), LowStockLevel = r.GetInt32(7), Description = r.GetString(8),
                        ImagePath = r.IsDBNull(9) ? null : r.GetString(9),
                        Icon = r.IsDBNull(10) ? null : r.GetString(10),
                    };
                    int slot = Catalog.Insert(c, item);
                    if (slot != r.GetInt32(2))
                        throw new InvalidDataException($"Slot gap on the {Catalog.GetCategory(c).Name} shelf: expected slot {slot}, found {r.GetInt32(2)}.");
                }

            var lines = new Dictionary<int, List<OrderLine>>();
            using (var cmd = BodegaDb.Command(conn, null, "SELECT order_id, item_id, item_name, category_code, qty, unit_price FROM order_items ORDER BY order_item_id"))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    if (!lines.TryGetValue(r.GetInt32(0), out var list)) lines[r.GetInt32(0)] = list = new();
                    list.Add(new OrderLine { ItemId = r.GetInt32(1), ItemName = r.GetString(2), CategoryCode = r.GetString(3), Qty = r.GetInt32(4), UnitPrice = r.GetDecimal(5) });
                }

            using (var cmd = BodegaDb.Command(conn, null,
                """
                SELECT o.order_id, o.order_no, o.customer_id, o.customer_name, cu.contact_no, o.address, o.payment_method, o.status, o.order_date, o.total
                FROM orders o JOIN customers cu ON cu.customer_id = o.customer_id
                ORDER BY o.order_date, o.order_id
                """))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    int id = r.GetInt32(0);
                    Orders.Append(new Order
                    {
                        Id = id, OrderNo = r.GetString(1), CustomerId = r.GetInt32(2), CustomerName = r.GetString(3),
                        ContactNo = r.GetString(4), Address = r.GetString(5), PaymentMethod = r.GetString(6), Status = r.GetString(7),
                        OrderDate = DateTime.ParseExact(r.GetString(8), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                        Total = r.GetDecimal(9),
                        Lines = lines.TryGetValue(id, out var ls) ? ls.ToArray() : Array.Empty<OrderLine>(),
                    });
                }
        }
    }

    public Item AddItem(int categoryIndex, ItemInput input)
    {
        Validate(input);
        lock (_sync)
        {
            if (Catalog.IsShelfFull(categoryIndex))
                throw new ShopException($"The {Catalog.GetCategory(categoryIndex).Name} shelf is full ({ShopCatalog.SlotCapacity} of {ShopCatalog.SlotCapacity}). Remove an item first.");
            if (Catalog.FindByName(input.Name) != null)
                throw new ShopException($"\"{input.Name.Trim()}\" is already on a shelf. Update or restock it instead.");

            var cat = Catalog.GetCategory(categoryIndex);
            int slot = Catalog.CountIn(categoryIndex);
            var now = Stamp();
            using var conn = _db.Open();
            using var tx = conn.BeginTransaction();
            long id = BodegaDb.Scalar<long>(conn, tx,
                """
                INSERT INTO items (category_id, slot_index, name, price, unit, quantity, low_stock_level, description, image_path, icon, is_sold, created_at, updated_at)
                VALUES ($cat, $slot, $name, $price, $unit, $qty, $low, $desc, $img, $icon, $sold, $t, $t); SELECT last_insert_rowid();
                """,
                ("$cat", cat.Id), ("$slot", slot), ("$name", input.Name.Trim()), ("$price", input.Price), ("$unit", input.Unit.Trim()),
                ("$qty", input.Quantity), ("$low", input.LowStockLevel), ("$desc", input.Description.Trim()), ("$img", input.ImagePath), ("$icon", input.Icon),
                ("$sold", input.Quantity == 0 ? 1 : 0), ("$t", now));
            if (input.Quantity > 0) Log(conn, tx, id, input.Quantity, "Opening stock", now);
            tx.Commit();

            var item = new Item
            {
                Id = (int)id, Name = input.Name.Trim(), Price = input.Price, Unit = input.Unit.Trim(), Quantity = input.Quantity,
                LowStockLevel = input.LowStockLevel, Description = input.Description.Trim(), ImagePath = input.ImagePath, Icon = input.Icon,
            };
            Catalog.Insert(categoryIndex, item);
            return item;
        }
    }

    public Item UpdateItem(int itemId, ItemInput input)
    {
        Validate(input);
        lock (_sync)
        {
            if (!Catalog.TryFind(itemId, out int c, out int i)) throw new ShopException("That item is no longer on the shelves.");
            var dup = Catalog.FindByName(input.Name);
            if (dup != null && dup.Id != itemId) throw new ShopException($"Another item is already named \"{input.Name.Trim()}\".");

            var current = Catalog.Get(c, i)!;
            int delta = input.Quantity - current.Quantity;
            var now = Stamp();
            using var conn = _db.Open();
            using var tx = conn.BeginTransaction();
            BodegaDb.Exec(conn, tx,
                """
                UPDATE items SET name=$name, price=$price, unit=$unit, quantity=$qty, low_stock_level=$low, description=$desc,
                       image_path=COALESCE($img, image_path), icon=COALESCE($icon, icon), is_sold=$sold, updated_at=$t
                WHERE item_id=$id
                """,
                ("$name", input.Name.Trim()), ("$price", input.Price), ("$unit", input.Unit.Trim()), ("$qty", input.Quantity),
                ("$low", input.LowStockLevel), ("$desc", input.Description.Trim()), ("$img", input.ImagePath), ("$icon", input.Icon),
                ("$sold", input.Quantity == 0 ? 1 : 0), ("$t", now), ("$id", itemId));
            if (delta != 0) Log(conn, tx, itemId, delta, "Admin stock correction", now);
            tx.Commit();

            return Catalog.Update(c, i, it =>
            {
                it.Name = input.Name.Trim(); it.Price = input.Price; it.Unit = input.Unit.Trim(); it.Quantity = input.Quantity;
                it.LowStockLevel = input.LowStockLevel; it.Description = input.Description.Trim();
                if (input.ImagePath != null) it.ImagePath = input.ImagePath;
                if (input.Icon != null) it.Icon = input.Icon;
            });
        }
    }

    public Item Restock(int itemId, int addQty)
    {
        if (addQty <= 0 || addQty > 10_000) throw new ShopException("Restock quantity must be between 1 and 10,000.");
        lock (_sync)
        {
            if (!Catalog.TryFind(itemId, out int c, out int i)) throw new ShopException("That item is no longer on the shelves.");
            var now = Stamp();
            using var conn = _db.Open();
            using var tx = conn.BeginTransaction();
            BodegaDb.Exec(conn, tx, "UPDATE items SET quantity = quantity + $q, is_sold = 0, updated_at = $t WHERE item_id = $id",
                ("$q", addQty), ("$t", now), ("$id", itemId));
            Log(conn, tx, itemId, addQty, "Replenish", now);
            tx.Commit();
            return Catalog.Update(c, i, it => it.Quantity += addQty);
        }
    }

    public Item RemoveItem(int itemId)
    {
        lock (_sync)
        {
            if (!Catalog.TryFind(itemId, out int c, out int i)) throw new ShopException("That item is no longer on the shelves.");
            var now = Stamp();
            var after = Catalog.TraverseCategory(c);
            using var conn = _db.Open();
            using var tx = conn.BeginTransaction();
            BodegaDb.Exec(conn, tx, "UPDATE items SET is_active = 0, slot_index = NULL, updated_at = $t WHERE item_id = $id", ("$t", now), ("$id", itemId));
            for (int k = i + 1; k < after.Length; k++)
                BodegaDb.Exec(conn, tx, "UPDATE items SET slot_index = $s, updated_at = $t WHERE item_id = $id", ("$s", k - 1), ("$t", now), ("$id", after[k].Id));
            tx.Commit();
            return Catalog.Delete(c, i);
        }
    }

    public Order Checkout(CheckoutRequest req)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(req.CustomerName) || req.CustomerName.Trim().Length < 2) problems.Add("Please enter the customer's full name.");
        var contact = OrderBook.NormalizeContact(req.ContactNo);
        if (contact.Length < 7 || contact.Length > 13) problems.Add("Please enter a valid contact number (e.g. 0917 123 4567).");
        if (string.IsNullOrWhiteSpace(req.Address) || req.Address.Trim().Length < 5) problems.Add("Please enter a delivery address.");
        if (!PaymentMethods.Contains(req.PaymentMethod)) problems.Add("Please choose a payment method.");
        if (req.Lines.Length == 0) problems.Add("Your cart is empty.");
        if (problems.Count > 0) throw new ShopException(problems.ToArray());

        lock (_sync)
        {
            var resolved = new (Item item, int c, int i, int qty)[req.Lines.Length];
            for (int k = 0; k < req.Lines.Length; k++)
            {
                var line = req.Lines[k];
                if (line.Qty <= 0) { problems.Add($"Invalid quantity for {line.Name}."); continue; }
                if (!Catalog.TryFind(line.ItemId, out int c, out int i)) { problems.Add($"{line.Name} is no longer available."); continue; }
                var item = Catalog.Get(c, i)!;
                if (item.IsSold) problems.Add($"{item.Name} is SOLD out.");
                else if (line.Qty > item.Quantity) problems.Add($"Only {item.Quantity} {item.Unit} of {item.Name} left, but you asked for {line.Qty}.");
                resolved[k] = (item, c, i, line.Qty);
            }
            if (problems.Count > 0) throw new ShopException(problems.ToArray());

            var orderDate = _clock();
            var now = Stamp();
            decimal total = 0;
            var orderLines = new OrderLine[resolved.Length];
            for (int k = 0; k < resolved.Length; k++)
            {
                var (item, c, _, qty) = resolved[k];
                orderLines[k] = new OrderLine { ItemId = item.Id, ItemName = item.Name, CategoryCode = Catalog.GetCategory(c).Code, Qty = qty, UnitPrice = item.Price };
                total += orderLines[k].LineTotal;
            }

            using var conn = _db.Open();
            using var tx = conn.BeginTransaction();
            long customerId = BodegaDb.Scalar<long>(conn, tx, "SELECT customer_id FROM customers WHERE contact_no = $c", ("$c", contact));
            if (customerId == 0)
                customerId = BodegaDb.Scalar<long>(conn, tx,
                    "INSERT INTO customers (name, contact_no, address, created_at, updated_at) VALUES ($n, $c, $a, $t, $t); SELECT last_insert_rowid();",
                    ("$n", req.CustomerName.Trim()), ("$c", contact), ("$a", req.Address.Trim()), ("$t", now));
            else
                BodegaDb.Exec(conn, tx, "UPDATE customers SET name=$n, address=$a, updated_at=$t WHERE customer_id=$id",
                    ("$n", req.CustomerName.Trim()), ("$a", req.Address.Trim()), ("$t", now), ("$id", customerId));

            string prefix = $"BB-{orderDate:yyMMdd}-";
            long todays = BodegaDb.Scalar<long>(conn, tx, "SELECT COUNT(*) FROM orders WHERE order_no LIKE $p", ("$p", prefix + "%"));
            string orderNo = $"{prefix}{todays + 1:0000}";

            long orderId = BodegaDb.Scalar<long>(conn, tx,
                """
                INSERT INTO orders (order_no, customer_id, customer_name, address, total, payment_method, status, order_date, created_at, updated_at)
                VALUES ($no, $cid, $name, $addr, $total, $pay, 'Placed', $date, $t, $t); SELECT last_insert_rowid();
                """,
                ("$no", orderNo), ("$cid", customerId), ("$name", req.CustomerName.Trim()), ("$addr", req.Address.Trim()),
                ("$total", total), ("$pay", req.PaymentMethod), ("$date", now), ("$t", now));

            foreach (var l in orderLines)
            {
                BodegaDb.Exec(conn, tx,
                    """
                    INSERT INTO order_items (order_id, item_id, item_name, category_code, qty, unit_price, created_at, updated_at)
                    VALUES ($o, $i, $n, $c, $q, $p, $t, $t)
                    """,
                    ("$o", orderId), ("$i", l.ItemId), ("$n", l.ItemName), ("$c", l.CategoryCode), ("$q", l.Qty), ("$p", l.UnitPrice), ("$t", now));
                int changed = BodegaDb.Exec(conn, tx,
                    "UPDATE items SET quantity = quantity - $q, is_sold = CASE WHEN quantity - $q = 0 THEN 1 ELSE 0 END, updated_at = $t WHERE item_id = $i AND quantity >= $q",
                    ("$q", l.Qty), ("$t", now), ("$i", l.ItemId));
                if (changed != 1) throw new ShopException($"Stock for {l.ItemName} changed. Please review your cart.");
                Log(conn, tx, l.ItemId, -l.Qty, $"Sold ({orderNo})", now);
            }
            tx.Commit();

            foreach (var (_, c, i, qty) in resolved) Catalog.Update(c, i, it => it.Quantity -= qty);
            var order = new Order
            {
                Id = (int)orderId, OrderNo = orderNo, CustomerId = (int)customerId, CustomerName = req.CustomerName.Trim(),
                ContactNo = contact, Address = req.Address.Trim(), PaymentMethod = req.PaymentMethod, Status = "Placed",
                OrderDate = DateTime.ParseExact(now, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), Total = total, Lines = orderLines,
            };
            Orders.Append(order);
            return order;
        }
    }

    public MonthlySale[] MonthlySalesFromView()
    {
        using var conn = _db.Open();
        using var cmd = BodegaDb.Command(conn, null, "SELECT year, month, order_count, total_sales FROM monthly_sales ORDER BY year DESC, month DESC");
        using var r = cmd.ExecuteReader();
        var list = new List<MonthlySale>();
        while (r.Read()) list.Add(new MonthlySale(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), 0, r.GetDecimal(3)));
        return list.ToArray();
    }

    public (string When, string Item, int Change, string Reason)[] RecentInventoryLog(int take = 25)
    {
        using var conn = _db.Open();
        using var cmd = BodegaDb.Command(conn, null,
            "SELECT l.logged_at, i.name, l.change_qty, l.reason FROM inventory_log l JOIN items i ON i.item_id = l.item_id ORDER BY l.log_id DESC LIMIT $n", ("$n", take));
        using var r = cmd.ExecuteReader();
        var list = new List<(string, string, int, string)>();
        while (r.Read()) list.Add((r.GetString(0), r.GetString(1), r.GetInt32(2), r.GetString(3)));
        return list.ToArray();
    }

    private static void Log(SqliteConnection conn, SqliteTransaction tx, long itemId, int change, string reason, string now) =>
        BodegaDb.Exec(conn, tx,
            "INSERT INTO inventory_log (item_id, change_qty, reason, logged_at, created_at, updated_at) VALUES ($i, $q, $r, $t, $t, $t)",
            ("$i", itemId), ("$q", change), ("$r", reason), ("$t", now));

    private static void Validate(ItemInput input)
    {
        var p = new List<string>();
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 80) p.Add("Item name is required (max 80 characters).");
        if (input.Price <= 0 || input.Price > 1_000_000) p.Add("Price must be greater than ₱0.");
        if (input.Quantity < 0 || input.Quantity > 10_000) p.Add("Quantity must be between 0 and 10,000.");
        if (input.LowStockLevel < 0 || input.LowStockLevel > 1000) p.Add("Low-stock level must be between 0 and 1,000.");
        if (string.IsNullOrWhiteSpace(input.Unit) || input.Unit.Trim().Length > 20) p.Add("Unit is required (e.g. pc, kg, pack).");
        if ((input.Description ?? "").Length > 500) p.Add("Description is limited to 500 characters.");
        input.Description ??= "";
        if (string.IsNullOrWhiteSpace(input.Icon)) input.Icon = null;
        else if (!Array.Exists(Data.Seed.IconChoices, x => x.Icon == input.Icon)) p.Add("Please pick an icon from the list.");
        if (p.Count > 0) throw new ShopException(p.ToArray());
    }
}
