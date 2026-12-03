<p align="center">
  <img src="src/BodegaBuena/wwwroot/img/logo.svg" width="96" alt="Bodega Buena logo" />
</p>

<h1 align="center">Bodega Buena</h1>
<p align="center"><em>Everything for the table, shelf by shelf.</em></p>

Bodega Buena is an online Noche Buena shop. Customers browse eight category shelves, open item details, fill a cart, check out with Cash on Delivery or GCash, and get a printable receipt. Admins manage the catalog, replenish stock and review monthly sales.

It is one of the four independent apps of **Handaan Suite**, and its required data structure is a **two-dimensional array**: the whole catalog lives in `Item?[8][12]`, which is 8 category shelves with 12 item slots each.

![Shop shelves](docs/screenshots/01-shop-shelves.png)

## Features

| Frame | What you can do |
|---|---|
| **Shop: category frames** | Eight wooden store shelves (Pasta & Noodles, Meats, Fruits, Cheese & Dairy, Desserts & Kakanin, Drinks, Salads & Sides, Condiments & Sauces), each drawn by walking its inner array. Every product sits on the shelf as a tile with its own icon painted like a product label, a yellow price card, a chalkboard stock tag and a big red SOLD stamp when it runs out. A "Presyo ngayon" chalkboard, a grid of aisle signs, a per-shelf page, and search with sorting by name or price. |
| **Item details** | Opened by index (`/item/{c}/{i}` reads `shop[c][i]`). Shows the image, name, price per unit, quantity available, description and availability ribbon ("Last stock! Only 3 left" or "Sold out"). **Buy now** adds the item and goes straight to checkout; **Add to cart** adds it and stays on the page. |
| **Customer / Cart** | Cart items with quantity editing, remove, empty cart and a running total. Takes the customer's name, contact number and address. Shows a full-cart warning and blocks adding more than the stock allows. |
| **Checkout** | Order summary, total and the configurable payment methods (COD, GCash). Stock is checked again when the order is placed. After placing: a success message, an order number (`BB-yyMMdd-####`), a printable receipt and **Go back shopping**. |
| **My Orders** | Order history found by contact number, plus orders placed from this browser. |
| **Admin** | Login with BCrypt-hashed passwords. Dashboard (total sales, orders, low-stock and sold counts, top sellers, monthly chart). Inventory per shelf showing each item's array slot `[c][i]` and `n of 12 slots`, with inline **Replenish**, edit, remove and an inventory log. Add item into the next free slot, with a shelf-full guard, an icon picker and optional image upload. Monthly sales grouped by year and month with per-month orders and top sellers. Searchable order records. |

### Inventory rules

- Buying reduces the quantity. An item becomes **SOLD** only when its quantity reaches 0.
- Replenishing adds stock, and a SOLD item becomes available again.
- An "Only N left" badge appears at or below each item's low-stock level.
- Checkout is refused when a requested quantity is more than the stock. The cart blocks this earlier too.
- Adding an item that is already in the cart raises its quantity instead of adding a second row. Invalid quantities and slots are rejected.
- A 13th item on a shelf gets a "Shelf full" message. A full cart (50 different items) gets a "Cart full" message.

## Look and feel

The shop is dressed as a Filipino **sari-sari store** with palengke signage, drawn entirely in CSS and inline SVG (no photos, no external assets):

- **Palette:** kraft cardboard `#E9D9B8` page, paper white `#FFFDF6`, ink `#141414`, sign red `#D7261E`, chrome yellow `#FFC21A`, cobalt `#1F4FD8`, leaf green `#1E8A3E`, plus darker red, cobalt and green shades for small text.
- **Type:** Alfa Slab One for sign-painted headings, prices and big numbers; Archivo for body and UI, using its width axis for condensed uppercase labels. Both are bundled in `wwwroot/fonts`, so the app works offline.
- **Motifs:** a yellow store signboard on a corrugated cobalt tin wall, jeepney stripe bands with chevrons, hand-painted category signs hanging over wooden shelves, slightly rotated price cards, chalkboard stock tags, a "listahan" notebook for the cart, receipt paper with torn edges and a BAYAD NA / COD rubber stamp, ledger-book tables in the back office and a hand-painted bar chart for monthly sales. Hard 3px ink borders and hard offset shadows throughout; a few parol stars carry the Noche Buena mood.

## The two-dimensional array

```csharp
public const int CategoryCount = 8;
public const int SlotCapacity = 12;

private readonly Item?[][] _shop;
private readonly int[] _itemCount;

_shop = new Item?[CategoryCount][];
for (int c = 0; c < CategoryCount; c++)
    _shop[c] = new Item?[SlotCapacity];
_itemCount = new int[CategoryCount];
```

| Operation | Method | Used by |
|---|---|---|
| Traverse | `TraverseCategory(c)`, `TraverseAll()` | Drawing shelves, admin inventory, dashboard |
| Access by index | `Get(c, i)` | Item details page, Buy / Add to cart |
| Insert | `Insert(c, item)`: next free slot `shop[c][itemCount[c]]` | Admin "Add item" |
| Update | `Update(c, i, change)` | Checkout (reduce stock), Replenish, Edit |
| Delete | `Delete(c, i)`: shifts later items left | Admin "Remove" |
| Search | `Search(term)`, `TryFind(id)`, `FindByName(name)` | Search box, cart validation, duplicate check |

The cart is a fixed-capacity `CartLine?[50]` array with a count (`Structures/Cart.cs`). Orders live in an order array, `Order[]` (`Structures/OrderBook.cs`). Monthly sales and top sellers are computed by traversing that array, and the result is cross-checked against the `monthly_sales` SQL view on the admin sales page.

SQLite stores everything permanently. On start-up `ShopService.Load()` rebuilds the arrays from the database. Every change is written to SQLite inside a transaction first, and the arrays change only after that write succeeds.

Full explanation for demos and defense: [docs/DATA_STRUCTURE.md](docs/DATA_STRUCTURE.md) · Database: [docs/ERD.md](docs/ERD.md) · Test results: [docs/TESTING.md](docs/TESTING.md)

## Tech stack

C# / .NET 8 · ASP.NET Core MVC with Razor views · SQLite through `Microsoft.Data.Sqlite` · `BCrypt.Net-Next` · hand-written CSS (`sarisari.css`, sari-sari store signage design system) · Lucide icons · Alfa Slab One + Archivo fonts (bundled) · xUnit.

## Run it

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
dotnet run --project src/BodegaBuena
```

Then open **http://localhost:5104**.

| | |
|---|---|
| Database | `src/BodegaBuena/App_Data/bodega_buena.db`, created and seeded on first run. Override with `Database:Path` in `appsettings.json` or the `Database__Path` environment variable. Delete the file to reset the shop. |
| Admin login | `admin` / `Handaan@2026` (seeded on first run from `Admin:Username` / `Admin:DefaultPassword`). The password is stored only as a BCrypt hash. |
| Payment methods | `Shop:PaymentMethods` in `appsettings.json`, default `["Cash on Delivery (COD)", "GCash"]` |
| Cart capacity | `Shop:CartCapacity`, default 50 |

## Tests

```bash
dotnet test
```

23 xUnit tests cover category indexing, insert and delete with shifting, the 12-slot capacity, search, cart operations and capacity, checkout totals, inventory updates, SOLD at zero, restock, monthly sales (array compared with the SQL view), BCrypt storage, item icons, upgrading older databases and restoring everything after a restart. See [docs/TESTING.md](docs/TESTING.md) for the end-to-end HTTP smoke tests as well.

## Project structure

```
src/BodegaBuena/
  Structures/      ShopCatalog (2D array), Cart (fixed array), OrderBook (order array)
  Domain/          Item, Category, CartLine, Order, OrderLine, MonthlySale, TopSeller
  Data/            BodegaDb (connection, schema), Seed (8 shelves, 34 items)
  Services/        ShopService (load / write-through logic), AdminAuth (BCrypt)
  Infrastructure/  CartSession (session cart), ShopOptions, formatting helpers
  Controllers/     Shop, Cart (cart + checkout), Orders (receipt, history), Admin
  Views/           Razor views for every frame
  wwwroot/         sarisari.css (design system), fonts, site.js, logo (parol in a crate)
tests/BodegaBuena.Tests/   StructureTests, PersistenceTests
docs/              DATA_STRUCTURE.md, ERD.md, TESTING.md, screenshots/
```

## Assumptions

**Design note:** the guideline suggests one shared "Pasko sa Gabi" palette and font pair for all four apps. At the client's request, each Handaan Suite app now has its own visual identity instead (Fiestack: fiesta street poster, Kadena Fiesta: komiks and teatro poster, Bodega Buena and Pila Buena: sari-sari and palengke signage). The required data structures, features and database rules are unchanged.

- **Third payment option.** The sketch leaves it blank, so only COD and GCash ship. Methods are configurable in `appsettings.json` and no official third option is invented.
- **Buy vs. Add to cart.** "Buy now" adds the chosen quantity to the cart and goes straight to checkout, or to the customer form if details are missing. Stock is reduced only when the order is placed, never when an item is just sitting in a cart.
- **Replenish and restock are one action.** It adds quantity and clears the SOLD state.
- **Removing an item** archives its database row (`is_active = 0`) instead of deleting it, so past orders keep their history. In the array the item really is deleted and later items shift left.
- **The order array grows.** It starts at 500 slots as in the guideline and doubles (allocate and copy) when full, so the shop never refuses an order. Shelves and the cart stay fixed-size, as the spec requires.
- **Edit keeps an item on its shelf.** To move an item to another category, remove it and add it again.
- **Customers are matched by contact number,** normalized to digits, so `+63 917…` and `0917…` are the same customer.
- **Seed prices** are the guideline's placeholder prices. Seed stock levels are chosen for the demo.

## Screenshots

| | |
|---|---|
| ![Item](docs/screenshots/02-item-details.png) | ![Cart](docs/screenshots/04-customer-cart.png) |
| ![Checkout](docs/screenshots/05-checkout.png) | ![Receipt](docs/screenshots/06-receipt.png) |
| ![Dashboard](docs/screenshots/07-admin-dashboard.png) | ![Inventory](docs/screenshots/08-admin-inventory.png) |
| ![Search](docs/screenshots/03-search.png) | ![Add item](docs/screenshots/09-admin-add-item.png) |
| ![Monthly sales](docs/screenshots/10-admin-monthly-sales.png) | ![Mobile shop](docs/screenshots/11-mobile-shop.png) |
| ![Mobile item](docs/screenshots/12-mobile-item.png) | ![Mobile admin](docs/screenshots/13-mobile-admin.png) |

---

Part of **Handaan Suite**, along with Pila Buena (queue), Fiestack (stack) and Kadena Fiesta (doubly linked list).
