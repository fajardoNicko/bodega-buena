# Bodega Buena: database (`bodega_buena.db`)

```mermaid
erDiagram
    categories ||--o{ items : "holds (inner array)"
    customers  ||--o{ orders : places
    orders     ||--|{ order_items : contains
    items      ||--o{ order_items : "sold as"
    items      ||--o{ inventory_log : "stock moves"

    categories {
        INTEGER category_id PK
        TEXT code UK "slug, e.g. meats"
        TEXT name
        TEXT icon
        INTEGER array_index UK "0..7 = outer array index"
        INTEGER slot_limit "12"
        TEXT created_at
        TEXT updated_at
    }
    items {
        INTEGER item_id PK
        INTEGER category_id FK
        INTEGER slot_index "0..11 = inner array index, NULL when removed"
        TEXT name
        REAL price
        TEXT unit
        INTEGER quantity "CHECK >= 0"
        INTEGER low_stock_level
        TEXT description
        TEXT image_path
        TEXT icon "Lucide icon name"
        INTEGER is_sold "1 when quantity = 0"
        INTEGER is_active "0 = removed from shelf"
        TEXT created_at
        TEXT updated_at
    }
    customers {
        INTEGER customer_id PK
        TEXT name
        TEXT contact_no UK "digits only"
        TEXT address
        TEXT created_at
        TEXT updated_at
    }
    orders {
        INTEGER order_id PK
        TEXT order_no UK "BB-yyMMdd-####"
        INTEGER customer_id FK
        TEXT customer_name "snapshot"
        TEXT address "snapshot"
        REAL total
        TEXT payment_method
        TEXT status
        TEXT order_date
        TEXT created_at
        TEXT updated_at
    }
    order_items {
        INTEGER order_item_id PK
        INTEGER order_id FK
        INTEGER item_id FK
        TEXT item_name "snapshot"
        TEXT category_code "snapshot"
        INTEGER qty "CHECK > 0"
        REAL unit_price "price at time of sale"
        TEXT created_at
        TEXT updated_at
    }
    inventory_log {
        INTEGER log_id PK
        INTEGER item_id FK
        INTEGER change_qty
        TEXT reason
        TEXT logged_at
        TEXT created_at
        TEXT updated_at
    }
    admins {
        INTEGER admin_id PK
        TEXT username UK
        TEXT password_hash "BCrypt"
        TEXT created_at
        TEXT updated_at
    }
```

## View

```sql
CREATE VIEW monthly_sales AS
    SELECT CAST(strftime('%Y', order_date) AS INTEGER) AS year,
           CAST(strftime('%m', order_date) AS INTEGER) AS month,
           COUNT(*)   AS order_count,
           SUM(total) AS total_sales
    FROM orders WHERE status <> 'Cancelled'
    GROUP BY year, month;
```

## Notes

- `UNIQUE (category_id, slot_index)` makes it impossible for two active items to share an array slot.
- Indexes: `items(category_id, slot_index)`, `orders(customer_id)`, `orders(order_date)`, `order_items(order_id)`, `order_items(item_id)`, `inventory_log(item_id)`.
- Every connection runs `PRAGMA foreign_keys = ON`, and dates are ISO text (`yyyy-MM-dd HH:mm:ss`).
- Order rows keep snapshots of the item name and price, so a later price change or item removal never rewrites history.
