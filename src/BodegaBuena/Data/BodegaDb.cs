using Microsoft.Data.Sqlite;

namespace BodegaBuena.Data;

public sealed class BodegaDb
{
    public string DatabasePath { get; }
    private readonly string _connectionString;

    public BodegaDb(string databasePath)
    {
        DatabasePath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
        }.ToString();
    }

    public SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON; PRAGMA journal_mode = WAL; PRAGMA busy_timeout = 5000;";
        cmd.ExecuteNonQuery();
        return conn;
    }

    public static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

    public void EnsureCreated(string adminUser, string adminPassword)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        Exec(conn, tx, Schema);
        Seed.Upgrade(conn, tx);
        if (Scalar<long>(conn, tx, "SELECT COUNT(*) FROM categories") == 0) Seed.Run(conn, tx);
        if (Scalar<long>(conn, tx, "SELECT COUNT(*) FROM admins") == 0)
        {
            Exec(conn, tx, "INSERT INTO admins (username, password_hash, created_at, updated_at) VALUES ($u, $h, $n, $n)",
                ("$u", adminUser), ("$h", BCrypt.Net.BCrypt.HashPassword(adminPassword, workFactor: 11)), ("$n", Now()));
        }
        tx.Commit();
    }

    public static int Exec(SqliteConnection conn, SqliteTransaction? tx, string sql, params (string name, object? value)[] args)
    {
        using var cmd = Command(conn, tx, sql, args);
        return cmd.ExecuteNonQuery();
    }

    public static T Scalar<T>(SqliteConnection conn, SqliteTransaction? tx, string sql, params (string name, object? value)[] args)
    {
        using var cmd = Command(conn, tx, sql, args);
        var result = cmd.ExecuteScalar();
        if (result is null || result is DBNull) return default!;
        return (T)Convert.ChangeType(result, typeof(T));
    }

    public static SqliteCommand Command(SqliteConnection conn, SqliteTransaction? tx, string sql, params (string name, object? value)[] args)
    {
        var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    public const string Schema = """
        CREATE TABLE IF NOT EXISTS categories (
            category_id  INTEGER PRIMARY KEY AUTOINCREMENT,
            code         TEXT    NOT NULL UNIQUE,
            name         TEXT    NOT NULL,
            icon         TEXT    NOT NULL DEFAULT 'package',
            array_index  INTEGER NOT NULL UNIQUE CHECK (array_index BETWEEN 0 AND 7),
            slot_limit   INTEGER NOT NULL DEFAULT 12,
            created_at   TEXT    NOT NULL,
            updated_at   TEXT    NOT NULL
        );

        CREATE TABLE IF NOT EXISTS items (
            item_id         INTEGER PRIMARY KEY AUTOINCREMENT,
            category_id     INTEGER NOT NULL REFERENCES categories(category_id),
            slot_index      INTEGER NULL CHECK (slot_index IS NULL OR slot_index BETWEEN 0 AND 11),
            name            TEXT    NOT NULL,
            price           REAL    NOT NULL CHECK (price >= 0),
            unit            TEXT    NOT NULL DEFAULT 'pc',
            quantity        INTEGER NOT NULL DEFAULT 0 CHECK (quantity >= 0),
            low_stock_level INTEGER NOT NULL DEFAULT 5,
            description     TEXT    NOT NULL DEFAULT '',
            image_path      TEXT    NULL,
            icon            TEXT    NULL,
            is_sold         INTEGER NOT NULL DEFAULT 0,
            is_active       INTEGER NOT NULL DEFAULT 1,
            created_at      TEXT    NOT NULL,
            updated_at      TEXT    NOT NULL,
            UNIQUE (category_id, slot_index)
        );
        CREATE INDEX IF NOT EXISTS ix_items_category ON items(category_id, slot_index);

        CREATE TABLE IF NOT EXISTS customers (
            customer_id  INTEGER PRIMARY KEY AUTOINCREMENT,
            name         TEXT NOT NULL,
            contact_no   TEXT NOT NULL UNIQUE,
            address      TEXT NOT NULL,
            created_at   TEXT NOT NULL,
            updated_at   TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS orders (
            order_id        INTEGER PRIMARY KEY AUTOINCREMENT,
            order_no        TEXT    NOT NULL UNIQUE,
            customer_id     INTEGER NOT NULL REFERENCES customers(customer_id),
            customer_name   TEXT    NOT NULL,
            address         TEXT    NOT NULL,
            total           REAL    NOT NULL,
            payment_method  TEXT    NOT NULL,
            status          TEXT    NOT NULL DEFAULT 'Placed',
            order_date      TEXT    NOT NULL,
            created_at      TEXT    NOT NULL,
            updated_at      TEXT    NOT NULL
        );
        CREATE INDEX IF NOT EXISTS ix_orders_customer ON orders(customer_id);
        CREATE INDEX IF NOT EXISTS ix_orders_date ON orders(order_date);

        CREATE TABLE IF NOT EXISTS order_items (
            order_item_id  INTEGER PRIMARY KEY AUTOINCREMENT,
            order_id       INTEGER NOT NULL REFERENCES orders(order_id) ON DELETE CASCADE,
            item_id        INTEGER NOT NULL REFERENCES items(item_id),
            item_name      TEXT    NOT NULL,
            category_code  TEXT    NOT NULL,
            qty            INTEGER NOT NULL CHECK (qty > 0),
            unit_price     REAL    NOT NULL,
            created_at     TEXT    NOT NULL,
            updated_at     TEXT    NOT NULL
        );
        CREATE INDEX IF NOT EXISTS ix_order_items_order ON order_items(order_id);
        CREATE INDEX IF NOT EXISTS ix_order_items_item ON order_items(item_id);

        CREATE TABLE IF NOT EXISTS inventory_log (
            log_id      INTEGER PRIMARY KEY AUTOINCREMENT,
            item_id     INTEGER NOT NULL REFERENCES items(item_id),
            change_qty  INTEGER NOT NULL,
            reason      TEXT    NOT NULL,
            logged_at   TEXT    NOT NULL,
            created_at  TEXT    NOT NULL,
            updated_at  TEXT    NOT NULL
        );
        CREATE INDEX IF NOT EXISTS ix_inventory_log_item ON inventory_log(item_id);

        CREATE TABLE IF NOT EXISTS admins (
            admin_id       INTEGER PRIMARY KEY AUTOINCREMENT,
            username       TEXT NOT NULL UNIQUE,
            password_hash  TEXT NOT NULL,
            created_at     TEXT NOT NULL,
            updated_at     TEXT NOT NULL
        );

        CREATE VIEW IF NOT EXISTS monthly_sales AS
            SELECT CAST(strftime('%Y', order_date) AS INTEGER) AS year,
                   CAST(strftime('%m', order_date) AS INTEGER) AS month,
                   COUNT(*)   AS order_count,
                   SUM(total) AS total_sales
            FROM orders
            WHERE status <> 'Cancelled'
            GROUP BY year, month;
        """;
}
