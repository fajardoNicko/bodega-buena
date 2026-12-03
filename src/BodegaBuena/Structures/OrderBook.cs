using BodegaBuena.Domain;

namespace BodegaBuena.Structures;

public sealed class OrderBook
{
    public const int InitialCapacity = 500;

    private Order[] _orders;
    private int _count;

    public OrderBook(int capacity = InitialCapacity)
    {
        _orders = new Order[Math.Max(1, capacity)];
    }

    public int Count => _count;
    public int Capacity => _orders.Length;

    public void Append(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (_count == _orders.Length)
        {
            var bigger = new Order[_orders.Length * 2];
            Array.Copy(_orders, bigger, _count);
            _orders = bigger;
        }
        _orders[_count++] = order;
    }

    public Order Get(int index)
    {
        if (index < 0 || index >= _count) throw new ArgumentOutOfRangeException(nameof(index));
        return _orders[index];
    }

    public void Clear() { Array.Clear(_orders, 0, _count); _count = 0; }

    public Order[] Recent(int take)
    {
        int n = Math.Min(take, _count);
        var result = new Order[n];
        for (int k = 0; k < n; k++) result[k] = _orders[_count - 1 - k];
        return result;
    }

    public Order? FindByNumber(string orderNo)
    {
        for (int i = 0; i < _count; i++)
            if (string.Equals(_orders[i].OrderNo, orderNo?.Trim(), StringComparison.OrdinalIgnoreCase)) return _orders[i];
        return null;
    }

    public Order[] ByContact(string contactNo)
    {
        string key = NormalizeContact(contactNo);
        var buffer = new Order[_count];
        int n = 0;
        for (int i = _count - 1; i >= 0; i--)
            if (NormalizeContact(_orders[i].ContactNo) == key) buffer[n++] = _orders[i];
        var result = new Order[n];
        Array.Copy(buffer, result, n);
        return result;
    }

    public Order[] InMonth(int year, int month)
    {
        var buffer = new Order[_count];
        int n = 0;
        for (int i = _count - 1; i >= 0; i--)
            if (_orders[i].OrderDate.Year == year && _orders[i].OrderDate.Month == month) buffer[n++] = _orders[i];
        var result = new Order[n];
        Array.Copy(buffer, result, n);
        return result;
    }

    public decimal TotalSales
    {
        get { decimal t = 0; for (int i = 0; i < _count; i++) t += _orders[i].Total; return t; }
    }

    public MonthlySale[] MonthlySales()
    {

        var keys = new int[_count];
        var orderCounts = new int[_count];
        var units = new int[_count];
        var totals = new decimal[_count];
        int buckets = 0;
        for (int i = 0; i < _count; i++)
        {
            var o = _orders[i];
            int key = o.OrderDate.Year * 100 + o.OrderDate.Month;
            int b = 0;
            while (b < buckets && keys[b] != key) b++;
            if (b == buckets) { keys[b] = key; buckets++; }
            orderCounts[b]++;
            totals[b] += o.Total;
            foreach (var l in o.Lines) units[b] += l.Qty;
        }
        var result = new MonthlySale[buckets];
        for (int b = 0; b < buckets; b++)
            result[b] = new MonthlySale(keys[b] / 100, keys[b] % 100, orderCounts[b], units[b], totals[b]);
        Array.Sort(result, (x, y) => (y.Year * 100 + y.Month).CompareTo(x.Year * 100 + x.Month));
        return result;
    }

    public TopSeller[] TopSellers(int take, int? year = null, int? month = null)
    {
        int maxLines = 0;
        for (int i = 0; i < _count; i++) maxLines += _orders[i].Lines.Length;
        var ids = new int[maxLines];
        var names = new string[maxLines];
        var codes = new string[maxLines];
        var qty = new int[maxLines];
        var revenue = new decimal[maxLines];
        int n = 0;
        for (int i = 0; i < _count; i++)
        {
            var o = _orders[i];
            if (year.HasValue && o.OrderDate.Year != year) continue;
            if (month.HasValue && o.OrderDate.Month != month) continue;
            foreach (var l in o.Lines)
            {
                int b = 0;
                while (b < n && ids[b] != l.ItemId) b++;
                if (b == n) { ids[b] = l.ItemId; names[b] = l.ItemName; codes[b] = l.CategoryCode; n++; }
                qty[b] += l.Qty;
                revenue[b] += l.LineTotal;
            }
        }
        var all = new TopSeller[n];
        for (int b = 0; b < n; b++) all[b] = new TopSeller(ids[b], names[b], codes[b], qty[b], revenue[b]);
        Array.Sort(all, (x, y) => y.UnitsSold != x.UnitsSold ? y.UnitsSold.CompareTo(x.UnitsSold) : y.Revenue.CompareTo(x.Revenue));
        int take2 = Math.Min(take, n);
        var top = new TopSeller[take2];
        Array.Copy(all, top, take2);
        return top;
    }

    public static string NormalizeContact(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var digits = new char[s.Length];
        int n = 0;
        foreach (var ch in s) if (char.IsDigit(ch)) digits[n++] = ch;
        var d = new string(digits, 0, n);
        if (d.StartsWith("63") && d.Length == 12) d = "0" + d[2..];
        return d;
    }
}
