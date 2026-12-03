using Microsoft.Data.Sqlite;

namespace BodegaBuena.Data;

internal static class Seed
{
    private sealed record SeedItem(string Name, decimal Price, string Unit, int Qty, string Description);

    private static readonly (string Code, string Name, string Icon, SeedItem[] Items)[] Shelves =
    {
        ("NB1", "Pasta & Noodles", "utensils", new SeedItem[]
        {
            new("Spaghetti", 120, "pack", 24, "Sweet-style Filipino spaghetti pack, good for a family of five."),
            new("Macaroni", 80, "pack", 20, "Elbow macaroni for sopas or macaroni salad."),
            new("Pancit Canton", 60, "pack", 30, "Stir-fry egg noodles — pampahaba ng buhay."),
            new("Pancit Bihon", 70, "pack", 18, "Thin rice noodles for a classic bihon guisado."),
        }),
        ("NB2", "Meats", "beef", new SeedItem[]
        {
            new("Christmas Ham", 850, "pc", 10, "Pineapple-glazed holiday ham, the centerpiece of the Noche Buena table."),
            new("Lechon Belly", 1200, "kg", 6, "Crispy-skinned rolled pork belly with lemongrass."),
            new("Embutido", 250, "roll", 15, "Steamed pork meatloaf with egg, raisins and sausage."),
            new("Chicken Barbecue", 300, "pack", 12, "Sweet soy-marinated chicken barbecue sticks, ready to grill."),
            new("Lumpiang Shanghai", 200, "pack", 3, "Frozen pork spring rolls, fry straight from the freezer."),
        }),
        ("NB3", "Fruits", "apple", new SeedItem[]
        {
            new("Apples", 30, "pc", 60, "Crisp red apples for the fruit bowl."),
            new("Grapes", 180, "kg", 8, "Seedless grapes — twelve for the New Year."),
            new("Oranges", 25, "pc", 50, "Sweet oranges for good luck and good health."),
            new("Pears", 40, "pc", 30, "Juicy pears for the fruit centerpiece."),
            new("Ponkan", 30, "pc", 40, "Easy-peel ponkan, a Christmas season favorite."),
        }),
        ("NB4", "Cheese & Dairy", "milk", new SeedItem[]
        {
            new("Queso de Bola", 400, "ball", 8, "Edam cheese ball in red wax, a must on the Noche Buena table."),
            new("Cream Cheese", 120, "box", 14, "Spreadable cream cheese for dips and desserts."),
            new("All-Purpose Cream", 45, "pack", 40, "For fruit salad, carbonara and graham float."),
            new("Condensed Milk", 50, "can", 36, "Sweetened condensed milk for leche flan and salads."),
        }),
        ("NB5", "Desserts & Kakanin", "cake-slice", new SeedItem[]
        {
            new("Fruit Salad", 180, "tub", 10, "Creamy fruit cocktail salad with nata and kaong."),
            new("Leche Flan", 200, "llanera", 9, "Silky caramel custard steamed in a llanera."),
            new("Bibingka", 150, "pc", 12, "Rice cake baked in banana leaves with salted egg."),
            new("Puto Bumbong", 120, "order", 2, "Purple sticky rice with margarine, sugar and niyog."),
        }),
        ("NB6", "Drinks", "cup-soda", new SeedItem[]
        {
            new("Hot Chocolate", 100, "pack", 20, "Tablea-style hot chocolate for Simbang Gabi mornings."),
            new("Red Wine", 450, "bottle", 7, "Fruity red wine for the midnight toast."),
            new("Soft Drinks 1.5L", 85, "bottle", 30, "Ice-cold 1.5-liter soft drink for the whole family."),
            new("Fruit Juice", 70, "liter", 25, "Mixed fruit juice drink, one liter."),
        }),
        ("NB7", "Salads & Sides", "salad", new SeedItem[]
        {
            new("Macaroni Salad", 150, "tub", 10, "Chicken macaroni salad with pineapple and cheese."),
            new("Potato Salad", 150, "tub", 8, "Creamy potato salad with egg and carrots."),
            new("Buko Pandan", 160, "tub", 9, "Young coconut and pandan jelly in sweet cream."),
            new("Pandesal", 40, "dozen", 30, "Warm, soft bread rolls — perfect with queso de bola."),
        }),
        ("NB8", "Condiments & Sauces", "flask-conical", new SeedItem[]
        {
            new("Banana Ketchup", 35, "bottle", 40, "Sweet banana ketchup for spaghetti and fried chicken."),
            new("Spaghetti Sauce", 45, "pouch", 40, "Filipino-style sweet spaghetti sauce."),
            new("Mayonnaise", 65, "jar", 22, "Real mayonnaise for salads and sandwiches."),
            new("Pickle Relish", 55, "jar", 18, "Sweet pickle relish for macaroni and potato salads."),
        }),
    };

    public static void Run(SqliteConnection conn, SqliteTransaction tx)
    {
        var now = BodegaDb.Now();
        for (int c = 0; c < Shelves.Length; c++)
        {
            var shelf = Shelves[c];
            var categoryId = BodegaDb.Scalar<long>(conn, tx,
                "INSERT INTO categories (code, name, icon, array_index, slot_limit, created_at, updated_at) VALUES ($c, $n, $i, $x, 12, $t, $t); SELECT last_insert_rowid();",
                ("$c", shelf.Code), ("$n", shelf.Name), ("$i", shelf.Icon), ("$x", c), ("$t", now));
            for (int s = 0; s < shelf.Items.Length; s++)
            {
                var it = shelf.Items[s];
                var itemId = BodegaDb.Scalar<long>(conn, tx,
                    """
                    INSERT INTO items (category_id, slot_index, name, price, unit, quantity, low_stock_level, description, is_sold, created_at, updated_at)
                    VALUES ($cat, $slot, $name, $price, $unit, $qty, 5, $desc, $sold, $t, $t); SELECT last_insert_rowid();
                    """,
                    ("$cat", categoryId), ("$slot", s), ("$name", it.Name), ("$price", it.Price), ("$unit", it.Unit),
                    ("$qty", it.Qty), ("$desc", it.Description), ("$sold", it.Qty == 0 ? 1 : 0), ("$t", now));
                BodegaDb.Exec(conn, tx,
                    "INSERT INTO inventory_log (item_id, change_qty, reason, logged_at, created_at, updated_at) VALUES ($i, $q, 'Opening stock', $t, $t, $t)",
                    ("$i", itemId), ("$q", it.Qty), ("$t", now));
            }
        }
    }
}
