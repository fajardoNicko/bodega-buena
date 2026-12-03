# Bodega Buena: test results

Run on 2026-12-03 with the .NET 8.0.428 SDK on Windows 11.

## Automated tests (`dotnet test`)

**23 passed, 0 failed.**

| Area | Test | What it proves |
|---|---|---|
| Category indexing | `Catalog_has_8_categories_with_12_slots_each` | 8×12 layout, default shelf keys, out-of-range indexes rejected |
| Access / insert | `Insert_places_items_in_next_free_slot_and_access_by_index_works` | `Insert` fills `shop[c][itemCount[c]]`; `Get(c,i)` returns the right item; coordinates are stored on the item |
| Array capacity | `Inserting_a_13th_item_throws_shelf_full` | 13th insert throws `ShelfFullException`; other shelves are unaffected |
| Deletion | `Delete_shifts_remaining_items_left_and_reports_shifted` | Deleting from the middle, end and start shifts left, keeps slots packed and fixes `SlotIndex` |
| Update | `Update_changes_item_in_place` | SOLD only at quantity 0; low stock at or below the threshold |
| Traverse / search | `Traverse_and_search_scan_every_shelf` | Row-major traversal order; search and find by id or name |
| Cart | `Add_merges_duplicates_instead_of_adding_rows` | No duplicate cart rows |
| Cart | `Full_cart_rejects_new_items_but_accepts_existing` | Fixed capacity enforced |
| Cart | `Invalid_entries_are_rejected` | Quantity 0, item id 0 and unknown items are rejected |
| Cart | `Remove_shifts_left_and_totals_are_correct` | Shift-left delete; `Total` and `TotalUnits` |
| Monthly sales | `Monthly_sales_group_by_year_and_month` | Grouping by year and month, totals, units; order array grows past its capacity |
| Top sellers | `Top_sellers_rank_by_units` | Ranking by units, then revenue |
| History | `Customer_history_matches_contact_ignoring_formatting` | `+63 917…` and `0917…` match |
| Restore | `Seed_builds_8_shelves_and_array_is_reconstructed_from_sqlite` | The array is rebuilt from SQLite with the right slots |
| Checkout | `Checkout_reduces_inventory_calculates_total_and_survives_restart` | Total ₱2,060 = 2×850 + 3×120; stock reduced; order and stock restored after restart |
| Checkout | `Checkout_over_stock_is_rejected_and_changes_nothing` | Over-stock order refused; nothing written |
| Inventory | `Item_becomes_sold_only_at_zero_and_restock_revives_it` | Low stock, then SOLD, then refused, then restocked and persisted |
| Capacity + delete | `Admin_insert_respects_shelf_capacity_and_delete_shift_persists` | Shelf full and duplicate-name guards; delete shift survives restart |
| History safety | `Removing_an_item_with_order_history_keeps_the_order` | Archived items keep their order lines |
| Sales | `Monthly_sales_from_array_match_sql_view` | Array totals equal the `monthly_sales` view; top seller correct |
| Icons | `Every_seeded_item_has_its_own_icon_and_admin_can_choose_one` | All 34 seeded items have an icon; admin-chosen icon persists; unknown icons rejected |
| Upgrade | `Databases_with_old_NB_codes_and_no_icons_are_upgraded` | Older databases get slug keys, item icons and updated order lines on start-up |
| Security | `Admin_password_is_stored_as_bcrypt_hash` | BCrypt hash, never plaintext; `PRAGMA foreign_keys` = 1 |

## End-to-end HTTP smoke tests

A Python script drove the running app (`http://localhost:5104`, fresh database) through real HTTP requests, including antiforgery tokens and cookies.

**Shop flow: passed**
- Home renders all eight shelves with their products. `/shelf/meats` loads; `/shelf/nope`, `/item/1/11` and `/item/9/0` return 404.
- Searching "spaghetti" finds 3 results (name and description matches). An unknown term shows the empty state.
- Add 2 Christmas Ham works. Adding 50 more is blocked ("only … available and you already have 2").
- Adding 3 Spaghetti makes the cart total ₱2,060.00. Changing ham to 1 makes it ₱1,210.00.
- Customer details lead to checkout. An invalid payment method is rejected. GCash places order `BB-261203-0001`, the receipt shows ₱1,210.00, and the ham stock drops from 10 to 9.
- The history lookup by contact number finds the order, and the cart is empty after checkout.
- A POST without an antiforgery token is rejected with 400.

**Admin flow: passed**
- `/admin/inventory` redirects to login when signed out. A wrong password is rejected; the right one opens the dashboard.
- The inventory lists all 34 seeded items. Adding 8 items to Pasta & Noodles places them in `shop[0][4]` … `shop[0][11]`.
- The 13th item is refused ("is full") and the shelf shows "Shelf full". A duplicate name and invalid input are rejected with messages.
- Removing Macaroni (`shop[0][1]`) shifts Pancit Canton into `[0][1]`.
- Editing Spaghetti's name and price shows up on the item page.
- Buying the last 2 Puto Bumbong turns it SOLD (stamp on the shelf, listed under the Sold filter). Replenishing +6 makes it available again.
- The monthly sales page shows "Array = SQL view ✓" and ₱240.00. Order search by customer name works.

**Restart: passed**
- After restarting the server on the same database, Pasta & Noodles still shows 11 items with the edited Spaghetti and without Macaroni, and Puto Bumbong shows 6 available.
