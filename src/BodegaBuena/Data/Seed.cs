using Microsoft.Data.Sqlite;

namespace BodegaBuena.Data;

internal static class Seed
{
    private sealed record SeedItem(string Name, decimal Price, string Unit, int Qty, string Icon, string Description);

    private static readonly (string Code, string LegacyCode, string Name, string Icon, SeedItem[] Items)[] Shelves =
    {
        ("pasta-noodles", "NB1", "Pasta & Noodles", "utensils", new SeedItem[]
        {
            new("Spaghetti", 120, "pack", 24, "utensils-crossed", "Sweet-style Filipino spaghetti pack, good for a family of five."),
            new("Macaroni", 80, "pack", 20, "soup", "Elbow macaroni for sopas or macaroni salad."),
            new("Pancit Canton", 60, "pack", 30, "utensils", "Stir-fry egg noodles, pampahaba ng buhay."),
            new("Pancit Bihon", 70, "pack", 18, "wheat", "Thin rice noodles for a classic bihon guisado."),
        }),
        ("meats", "NB2", "Meats", "beef", new SeedItem[]
        {
            new("Christmas Ham", 850, "pc", 10, "ham", "Pineapple-glazed holiday ham, the centerpiece of the Noche Buena table."),
            new("Lechon Belly", 1200, "kg", 6, "flame", "Crispy-skinned rolled pork belly with lemongrass."),
            new("Embutido", 250, "roll", 15, "beef", "Steamed pork meatloaf with egg, raisins and sausage."),
            new("Chicken Barbecue", 300, "pack", 12, "drumstick", "Sweet soy-marinated chicken barbecue sticks, ready to grill."),
            new("Lumpiang Shanghai", 200, "pack", 3, "sandwich", "Frozen pork spring rolls, fry straight from the freezer."),
        }),
        ("fruits", "NB3", "Fruits", "apple", new SeedItem[]
        {
            new("Apples", 30, "pc", 60, "apple", "Crisp red apples for the fruit bowl."),
            new("Grapes", 180, "kg", 8, "grape", "Seedless grapes, twelve for the New Year."),
            new("Oranges", 25, "pc", 50, "citrus", "Sweet oranges for good luck and good health."),
            new("Pears", 40, "pc", 30, "leaf", "Juicy pears for the fruit centerpiece."),
            new("Ponkan", 30, "pc", 40, "cherry", "Easy-peel ponkan, a Christmas season favorite."),
        }),
        ("cheese-dairy", "NB4", "Cheese & Dairy", "milk", new SeedItem[]
        {
            new("Queso de Bola", 400, "ball", 8, "circle-dot", "Edam cheese ball in red wax, a must on the Noche Buena table."),
            new("Cream Cheese", 120, "box", 14, "package", "Spreadable cream cheese for dips and desserts."),
            new("All-Purpose Cream", 45, "pack", 40, "milk", "For fruit salad, carbonara and graham float."),
            new("Condensed Milk", 50, "can", 36, "glass-water", "Sweetened condensed milk for leche flan and salads."),
        }),
        ("desserts-kakanin", "NB5", "Desserts & Kakanin", "cake-slice", new SeedItem[]
        {
            new("Fruit Salad", 180, "tub", 10, "cherry", "Creamy fruit cocktail salad with nata and kaong."),
            new("Leche Flan", 200, "llanera", 9, "dessert", "Silky caramel custard steamed in a llanera."),
            new("Bibingka", 150, "pc", 12, "cake", "Rice cake baked in banana leaves with salted egg."),
            new("Puto Bumbong", 120, "order", 2, "cake-slice", "Purple sticky rice with margarine, sugar and niyog."),
        }),
        ("drinks", "NB6", "Drinks", "cup-soda", new SeedItem[]
        {
            new("Hot Chocolate", 100, "pack", 20, "coffee", "Tablea-style hot chocolate for Simbang Gabi mornings."),
            new("Red Wine", 450, "bottle", 7, "wine", "Fruity red wine for the midnight toast."),
            new("Soft Drinks 1.5L", 85, "bottle", 30, "cup-soda", "Ice-cold 1.5-liter soft drink for the whole family."),
            new("Fruit Juice", 70, "liter", 25, "citrus", "Mixed fruit juice drink, one liter."),
        }),
        ("salads-sides", "NB7", "Salads & Sides", "salad", new SeedItem[]
        {
            new("Macaroni Salad", 150, "tub", 10, "salad", "Chicken macaroni salad with pineapple and cheese."),
            new("Potato Salad", 150, "tub", 8, "carrot", "Creamy potato salad with egg and carrots."),
            new("Buko Pandan", 160, "tub", 9, "leafy-green", "Young coconut and pandan jelly in sweet cream."),
            new("Pandesal", 40, "dozen", 30, "croissant", "Warm, soft bread rolls. Perfect with queso de bola."),
        }),
        ("condiments-sauces", "NB8", "Condiments & Sauces", "flask-conical", new SeedItem[]
        {
            new("Banana Ketchup", 35, "bottle", 40, "banana", "Sweet banana ketchup for spaghetti and fried chicken."),
            new("Spaghetti Sauce", 45, "pouch", 40, "flask-conical", "Filipino-style sweet spaghetti sauce."),
            new("Mayonnaise", 65, "jar", 22, "egg", "Real mayonnaise for salads and sandwiches."),
            new("Pickle Relish", 55, "jar", 18, "sprout", "Sweet pickle relish for macaroni and potato salads."),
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
                    INSERT INTO items (category_id, slot_index, name, price, unit, quantity, low_stock_level, description, icon, is_sold, created_at, updated_at)
                    VALUES ($cat, $slot, $name, $price, $unit, $qty, 5, $desc, $icon, $sold, $t, $t); SELECT last_insert_rowid();
                    """,
                    ("$cat", categoryId), ("$slot", s), ("$name", it.Name), ("$price", it.Price), ("$unit", it.Unit),
                    ("$qty", it.Qty), ("$desc", it.Description), ("$icon", it.Icon), ("$sold", it.Qty == 0 ? 1 : 0), ("$t", now));
                BodegaDb.Exec(conn, tx,
                    "INSERT INTO inventory_log (item_id, change_qty, reason, logged_at, created_at, updated_at) VALUES ($i, $q, 'Opening stock', $t, $t, $t)",
                    ("$i", itemId), ("$q", it.Qty), ("$t", now));
            }
        }
    }

    public static void Upgrade(SqliteConnection conn, SqliteTransaction tx)
    {
        bool hasIcon = false;
        using (var cmd = BodegaDb.Command(conn, tx, "PRAGMA table_info(items)"))
        using (var r = cmd.ExecuteReader())
            while (r.Read())
                if (r.GetString(1) == "icon") hasIcon = true;
        if (!hasIcon) BodegaDb.Exec(conn, tx, "ALTER TABLE items ADD COLUMN icon TEXT NULL");

        var now = BodegaDb.Now();
        foreach (var shelf in Shelves)
        {
            BodegaDb.Exec(conn, tx, "UPDATE categories SET code = $new, updated_at = $t WHERE code = $old",
                ("$new", shelf.Code), ("$old", shelf.LegacyCode), ("$t", now));
            BodegaDb.Exec(conn, tx, "UPDATE order_items SET category_code = $new WHERE category_code = $old",
                ("$new", shelf.Code), ("$old", shelf.LegacyCode));
            foreach (var it in shelf.Items)
                BodegaDb.Exec(conn, tx, "UPDATE items SET icon = $icon WHERE icon IS NULL AND name = $name",
                    ("$icon", it.Icon), ("$name", it.Name));
        }
    }

    public static readonly (string Icon, string Label)[] IconChoices =
    {
        ("utensils-crossed", "Pasta / plate"), ("utensils", "Noodles / meal"), ("soup", "Soup / sopas"), ("wheat", "Grains / noodles"),
        ("ham", "Ham"), ("beef", "Pork / beef"), ("drumstick", "Chicken"), ("flame", "Roasted / lechon"), ("fish", "Fish"),
        ("sandwich", "Rolls / lumpia"), ("egg", "Egg / mayo"), ("apple", "Apple"), ("grape", "Grapes"), ("citrus", "Citrus / juice"),
        ("cherry", "Fruit"), ("banana", "Banana"), ("leaf", "Pear / leaf"), ("circle-dot", "Cheese ball"), ("package", "Boxed item"),
        ("milk", "Milk / cream"), ("glass-water", "Can / glass"), ("dessert", "Flan / dessert"), ("cake", "Cake / bibingka"),
        ("cake-slice", "Kakanin"), ("cookie", "Cookies"), ("candy", "Candy"), ("coffee", "Hot drink"), ("wine", "Wine"),
        ("cup-soda", "Soft drink"), ("beer", "Beer"), ("salad", "Salad"), ("carrot", "Vegetables"), ("leafy-green", "Greens / pandan"),
        ("croissant", "Bread"), ("flask-conical", "Sauce"), ("sprout", "Pickles / relish"), ("gift", "Gift pack"),
    };
}
