using BodegaBuena.Domain;

namespace BodegaBuena.Structures;

public sealed class CartFullException : InvalidOperationException
{
    public CartFullException(int capacity) : base($"Your cart is full ({capacity} different items). Check out or remove an item first.") { }
}

public sealed class Cart
{
    public const int DefaultCapacity = 50;

    private readonly CartLine?[] _lines;
    private int _count;

    public Cart(int capacity = DefaultCapacity)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        _lines = new CartLine?[capacity];
    }

    public int Capacity => _lines.Length;
    public int Count => _count;
    public bool IsEmpty => _count == 0;
    public bool IsFull => _count >= _lines.Length;

    public int TotalUnits
    {
        get { int u = 0; for (int i = 0; i < _count; i++) u += _lines[i]!.Qty; return u; }
    }

    public decimal Total
    {
        get { decimal t = 0; for (int i = 0; i < _count; i++) t += _lines[i]!.LineTotal; return t; }
    }

    public int IndexOf(int itemId)
    {
        for (int i = 0; i < _count; i++)
            if (_lines[i]!.ItemId == itemId) return i;
        return -1;
    }

    public CartLine? Get(int index) => index >= 0 && index < _count ? _lines[index] : null;

    public int Add(CartLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.Qty <= 0) throw new ArgumentException("Quantity must be at least 1.");
        if (line.ItemId <= 0) throw new ArgumentException("Invalid item.");
        int existing = IndexOf(line.ItemId);
        if (existing >= 0)
        {
            _lines[existing]!.Qty += line.Qty;
            _lines[existing]!.UnitPrice = line.UnitPrice;
            return _lines[existing]!.Qty;
        }
        if (IsFull) throw new CartFullException(_lines.Length);
        _lines[_count++] = line;
        return line.Qty;
    }

    public void ChangeQuantity(int itemId, int qty)
    {
        int i = IndexOf(itemId);
        if (i < 0) throw new InvalidOperationException("That item is not in your cart.");
        if (qty <= 0) { RemoveAt(i); return; }
        _lines[i]!.Qty = qty;
    }

    public bool Remove(int itemId)
    {
        int i = IndexOf(itemId);
        if (i < 0) return false;
        RemoveAt(i);
        return true;
    }

    public void RemoveAt(int index)
    {
        if (index < 0 || index >= _count) throw new ArgumentOutOfRangeException(nameof(index));
        for (int k = index; k < _count - 1; k++) _lines[k] = _lines[k + 1];
        _lines[--_count] = null;
    }

    public void Clear()
    {
        for (int i = 0; i < _count; i++) _lines[i] = null;
        _count = 0;
    }

    public CartLine[] Lines()
    {
        var copy = new CartLine[_count];
        for (int i = 0; i < _count; i++) copy[i] = _lines[i]!;
        return copy;
    }

    public static Cart FromLines(CartLine[]? lines, int capacity = DefaultCapacity)
    {
        var cart = new Cart(capacity);
        if (lines == null) return cart;
        foreach (var l in lines)
        {
            if (cart.IsFull) break;
            if (l.Qty > 0 && l.ItemId > 0) cart.Add(l);
        }
        return cart;
    }
}
