using BodegaBuena.Domain;

namespace BodegaBuena.Structures;

public sealed class ShelfFullException : InvalidOperationException
{
    public ShelfFullException(string name, int capacity)
        : base($"The {name} shelf is full ({capacity} of {capacity} slots used). Remove an item first.") { }
}

public sealed class ShopCatalog
{
    public const int CategoryCount = 8;
    public const int SlotCapacity = 12;

    private readonly Item?[][] _shop;
    private readonly int[] _itemCount;
    private readonly Category[] _categories;

    public ShopCatalog()
    {
        _shop = new Item?[CategoryCount][];
        for (int c = 0; c < CategoryCount; c++)
            _shop[c] = new Item?[SlotCapacity];
        _itemCount = new int[CategoryCount];
        _categories = new Category[CategoryCount];
        for (int c = 0; c < CategoryCount; c++)
            _categories[c] = new Category { Index = c, Code = $"shelf-{c + 1}", Name = $"Category {c + 1}", SlotLimit = SlotCapacity };
    }

    public void SetCategory(int c, Category category)
    {
        CheckCategory(c);
        category.Index = c;
        _categories[c] = category;
    }

    public Category GetCategory(int c) { CheckCategory(c); return _categories[c]; }

    public Category[] Categories()
    {
        var copy = new Category[CategoryCount];
        for (int c = 0; c < CategoryCount; c++) copy[c] = _categories[c];
        return copy;
    }

    public string CategoryNameForCode(string code)
    {
        int c = IndexOfCategoryCode(code);
        return c >= 0 ? _categories[c].Name : code;
    }

    public int IndexOfCategoryCode(string code)
    {
        for (int c = 0; c < CategoryCount; c++)
            if (string.Equals(_categories[c].Code, code, StringComparison.OrdinalIgnoreCase)) return c;
        return -1;
    }

    public int CountIn(int c) { CheckCategory(c); return _itemCount[c]; }
    public bool IsShelfFull(int c) => CountIn(c) >= SlotCapacity;
    public int FreeSlots(int c) => SlotCapacity - CountIn(c);

    public int TotalItems
    {
        get { int t = 0; for (int c = 0; c < CategoryCount; c++) t += _itemCount[c]; return t; }
    }

    public Item? Get(int c, int i)
    {
        CheckCategory(c);
        if (i < 0 || i >= SlotCapacity) throw new ArgumentOutOfRangeException(nameof(i), $"Slot must be 0..{SlotCapacity - 1}.");
        return _shop[c][i];
    }

    public int Insert(int c, Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        CheckCategory(c);
        if (_itemCount[c] >= SlotCapacity) throw new ShelfFullException(_categories[c].Name, SlotCapacity);
        int slot = _itemCount[c];
        item.CategoryIndex = c;
        item.SlotIndex = slot;
        _shop[c][slot] = item;
        _itemCount[c]++;
        return slot;
    }

    public Item Update(int c, int i, Action<Item> change)
    {
        var item = Get(c, i) ?? throw new InvalidOperationException($"Slot {i} on the {_categories[c].Name} shelf is empty.");
        change(item);
        item.CategoryIndex = c;
        item.SlotIndex = i;
        return item;
    }

    public Item Delete(int c, int i, out Item[] shifted)
    {
        CheckCategory(c);
        if (i < 0 || i >= _itemCount[c]) throw new ArgumentOutOfRangeException(nameof(i), "No item in that slot.");
        var removed = _shop[c][i]!;
        int moved = _itemCount[c] - 1 - i;
        shifted = new Item[moved];
        for (int k = i; k < _itemCount[c] - 1; k++)
        {
            _shop[c][k] = _shop[c][k + 1];
            _shop[c][k]!.SlotIndex = k;
            shifted[k - i] = _shop[c][k]!;
        }
        _shop[c][_itemCount[c] - 1] = null;
        _itemCount[c]--;
        return removed;
    }

    public Item Delete(int c, int i) => Delete(c, i, out _);

    public Item[] TraverseCategory(int c)
    {
        CheckCategory(c);
        var result = new Item[_itemCount[c]];
        for (int i = 0; i < _itemCount[c]; i++) result[i] = _shop[c][i]!;
        return result;
    }

    public Item[] TraverseAll()
    {
        var result = new Item[TotalItems];
        int k = 0;
        for (int c = 0; c < CategoryCount; c++)
            for (int i = 0; i < _itemCount[c]; i++)
                result[k++] = _shop[c][i]!;
        return result;
    }

    public Item[] Search(string term)
    {
        if (string.IsNullOrWhiteSpace(term)) return TraverseAll();
        term = term.Trim();
        var buffer = new Item[TotalItems];
        int found = 0;
        for (int c = 0; c < CategoryCount; c++)
            for (int i = 0; i < _itemCount[c]; i++)
            {
                var it = _shop[c][i]!;
                if (it.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    it.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    _categories[c].Name.Contains(term, StringComparison.OrdinalIgnoreCase))
                    buffer[found++] = it;
            }
        var result = new Item[found];
        Array.Copy(buffer, result, found);
        return result;
    }

    public bool TryFind(int itemId, out int c, out int i)
    {
        for (c = 0; c < CategoryCount; c++)
            for (i = 0; i < _itemCount[c]; i++)
                if (_shop[c][i]!.Id == itemId) return true;
        c = -1; i = -1;
        return false;
    }

    public Item? FindById(int itemId) => TryFind(itemId, out var c, out var i) ? _shop[c][i] : null;

    public Item? FindByName(string name)
    {
        for (int c = 0; c < CategoryCount; c++)
            for (int i = 0; i < _itemCount[c]; i++)
                if (string.Equals(_shop[c][i]!.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)) return _shop[c][i];
        return null;
    }

    public void Clear()
    {
        for (int c = 0; c < CategoryCount; c++)
        {
            for (int i = 0; i < SlotCapacity; i++) _shop[c][i] = null;
            _itemCount[c] = 0;
        }
    }

    private static void CheckCategory(int c)
    {
        if (c < 0 || c >= CategoryCount)
            throw new ArgumentOutOfRangeException(nameof(c), $"Category index must be 0..{CategoryCount - 1}.");
    }
}
