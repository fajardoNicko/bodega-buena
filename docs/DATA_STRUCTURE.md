# Bodega Buena: the two-dimensional array

This document explains how the shop catalog uses a hand-written two-dimensional array, in enough detail to demonstrate and defend it.

## 1. Layout

The catalog is a **jagged 2D array**: an outer array of 8 categories, where each element is an inner array of 12 item slots.

```
              slot →  0          1          2          3        …   11
shop[0]  Pasta   [Spaghetti][Macaroni ][P.Canton ][P.Bihon  ][ null ]…[ null ]   itemCount[0] = 4
shop[1]  Meats   [Xmas Ham ][Lechon   ][Embutido ][Chk BBQ  ][Shanghai][null]…   itemCount[1] = 5
shop[2]  Fruits  [Apples   ][Grapes   ][Oranges  ][Pears    ][Ponkan][null]…     itemCount[2] = 5
  ⋮
shop[7]  Sauces  [B.Ketchup][Sp.Sauce ][Mayo     ][Relish   ][ null ]…[ null ]   itemCount[7] = 4
```

```csharp
Item?[][] _shop = new Item?[8][];                      // outer array: categories
for (int c = 0; c < 8; c++) _shop[c] = new Item?[12];   // inner arrays: 12 slots each
int[] _itemCount = new int[8];                          // occupied slots per category
```

**Invariant:** in every category, items always occupy slots `0 … itemCount[c]-1` with no gaps, and every slot after that is `null`. Insert and delete keep this true. `Item.CategoryIndex` and `Item.SlotIndex` always match the item's real position.

Source: `src/BodegaBuena/Structures/ShopCatalog.cs`

## 2. Operations

| Operation | Method | How it works | Cost |
|---|---|---|---|
| **Access by index** | `Get(c, i)` | Returns `_shop[c][i]` directly, after checking that `0 ≤ c < 8` and `0 ≤ i < 12`. | O(1) |
| **Traverse (one shelf)** | `TraverseCategory(c)` | Loops `i = 0 … itemCount[c]-1`. | O(n) |
| **Traverse (all)** | `TraverseAll()` | Nested loop: categories, then slots (row-major order). | O(8·12) |
| **Insert** | `Insert(c, item)` | If `itemCount[c] == 12`, throws `ShelfFullException`. Otherwise puts the item in `_shop[c][itemCount[c]]` and increments the count. | O(1) |
| **Update** | `Update(c, i, change)` | Changes the item in place (quantity, price, …). | O(1) |
| **Delete** | `Delete(c, i)` | Moves each item from slot `k+1` to slot `k` for `k = i … count-2`, sets the last slot to `null`, decrements `itemCount[c]` and fixes each moved item's `SlotIndex`. | O(n) |
| **Search** | `Search(term)` | Linear scan of every occupied slot, matching name, description or category name. | O(8·12) |
| **Find by id** | `TryFind(id, out c, out i)` | Linear scan that returns the coordinates. Used to validate carts and checkouts. | O(8·12) |

### Example: deleting `shop[0][1]` (Macaroni)

```
before: [Spaghetti][Macaroni][P.Canton][P.Bihon][null]…   itemCount[0] = 4
step 1: shop[0][1] = shop[0][2]   → [Spaghetti][P.Canton][P.Canton][P.Bihon]
step 2: shop[0][2] = shop[0][3]   → [Spaghetti][P.Canton][P.Bihon ][P.Bihon]
step 3: shop[0][3] = null; itemCount[0] = 3
after:  [Spaghetti][P.Canton][P.Bihon][null]…
```

## 3. Supporting arrays

### Cart: fixed capacity (`Structures/Cart.cs`)

```csharp
CartLine?[] _lines = new CartLine?[50];
int _count;
```

- `Add(line)`: linear search for the same item. If found, its quantity goes up, so there are no duplicate rows. Otherwise the line goes into `_lines[_count++]`. When the cart is full, `CartFullException` is thrown.
- `Remove(itemId)` / `RemoveAt(i)`: shift left, the same way as the catalog delete.
- `ChangeQuantity(itemId, qty)`: a quantity of 0 removes the line.
- `Total` / `TotalUnits`: traverse the array and add up.
- The cart is saved in the user's session as the occupied part of the array and rebuilt with `Cart.FromLines` on every request.

### Order array (`Structures/OrderBook.cs`)

```csharp
Order[] _orders = new Order[500];
int _count;
```

- `Append(order)`: when full, allocates `new Order[2 * length]` and copies the old elements (a classic dynamic array).
- `MonthlySales()`: traverses all orders and accumulates into parallel arrays keyed by `year*100 + month`, then sorts newest first.
- `TopSellers(n, year?, month?)`: accumulates units and revenue per item id into parallel arrays, then sorts.
- `ByContact(contact)` / `FindByNumber(no)` / `InMonth(y, m)`: linear scans.

## 4. How the arrays work with SQLite

SQLite (`App_Data/bodega_buena.db`) is the permanent store. The arrays are the working memory that the screens use.

```
            start-up                         every change (admin or checkout)
┌──────────┐  Load()  ┌───────────────┐      ┌──────────────────────────────┐
│ SQLite   │ ───────▶ │ Item[8][12]   │      │ 1. validate against arrays   │
│ items    │          │ itemCount[8]  │      │ 2. BEGIN; write SQLite; COMMIT│
│ orders   │ ───────▶ │ Order[]       │      │ 3. only then mutate arrays   │
└──────────┘          └───────────────┘      └──────────────────────────────┘
```

1. **Load** (`ShopService.Load`): reads `categories` ordered by `array_index` into the 8 category headers. Then it reads active `items` ordered by `(array_index, slot_index)` and calls `Insert(c, item)` for each. It checks that the slot returned equals the stored `slot_index`, so a gap in the data is caught immediately. Finally it reads `orders` with their `order_items` into the order array in date order.
2. **Insert item**: SQLite gets `slot_index = itemCount[c]`, then the array `Insert` puts the item in that same slot.
3. **Remove item**: in one transaction the row is archived (`is_active = 0`, `slot_index = NULL`) and every later item's `slot_index` goes down by one. Then `Delete(c, i)` shifts the array the same way.
4. **Checkout**: every cart line is looked up in the array with `TryFind`, and stock and prices are taken from the array, not from the cart. In one transaction the customer is upserted and the order, its lines, the quantity decrements and the inventory log rows are written. The `UPDATE … WHERE quantity >= qty` guard makes the database refuse overselling even under concurrency. After commit the array quantities are reduced and the order is appended to the order array.
5. **Consistency**: all mutations run under one lock. If the SQLite transaction throws, the arrays are untouched.

## 5. Walkthrough for a demo

1. Open the shop. Each crate is one `shop[c]`, drawn by traversing its inner array. The shopper sees only products. The array positions are shown to the admin on **Admin → Inventory**, where the Slot column is `[c][i]`.
2. Click Lumpiang Shanghai. The URL is `/item/1/4`, which is `shop[1][4]`, and the "Only 3 left" ribbon comes from `Quantity <= LowStockLevel`.
3. Add 3 to the cart, then try to add 1 more: it is blocked because cart quantity plus the new quantity is more than the stock.
4. Check out. The item turns **SOLD**, a red stamp appears on its tile, and the admin inventory shows it under "Sold".
5. Sign in as admin and replenish 10. It is available again.
6. Add 8 items to Pasta & Noodles: the inventory shows "12 items of 12 slots" and the shelf option says "Shelf full". Try a 13th and the request is refused.
7. In **Admin → Inventory**, remove an item in the middle of Pasta & Noodles. Watch the Slot column `[0][i]` of later items go down by one.
8. Restart the app. Everything is rebuilt from SQLite in the same slots.
