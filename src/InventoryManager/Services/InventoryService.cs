using InventoryManager.Data;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Services;

public sealed class InventoryService(IDbContextFactory<InventoryDbContext> dbFactory, InventoryNotifier notifier)
{
    /// <summary>
    /// Products with stock/revenue calculated from the transaction ledger.
    /// SQLite can't aggregate decimals, and the data set is small, so the maths runs in memory.
    /// </summary>
    public async Task<List<ProductSummary>> GetSummariesAsync(bool includeArchived = false, int? categoryId = null, bool mainChartOnly = false)
    {
        await using var db = await dbFactory.CreateDbContextAsync();

        var productQuery = db.Products.AsNoTracking().Include(p => p.FilamentType).Include(p => p.Category).Include(p => p.FieldValues).AsQueryable();
        if (!includeArchived) productQuery = productQuery.Where(p => !p.IsArchived);
        if (mainChartOnly) productQuery = productQuery.Where(p => p.ShowOnMainChart);
        if (categoryId is not null)
        {
            // A category includes everything in its subcategories.
            var all = await db.Categories.AsNoTracking().Select(c => new { c.Id, c.ParentId }).ToListAsync();
            var ids = new HashSet<int> { categoryId.Value };
            bool added;
            do
            {
                added = false;
                foreach (var c in all)
                    if (c.ParentId is int pid && ids.Contains(pid) && ids.Add(c.Id)) added = true;
            } while (added);
            productQuery = productQuery.Where(p => p.CategoryId != null && ids.Contains(p.CategoryId.Value));
        }
        var products = await productQuery.ToListAsync();

        var productIds = products.Select(p => p.Id).ToList();
        var items = await db.TransactionItems.AsNoTracking()
            .Where(i => productIds.Contains(i.ProductId))
            .Select(i => new { i.ProductId, i.Transaction.Type, i.Quantity, i.UnitPrice, i.UnitCost })
            .ToListAsync();

        var summaries = products.ToDictionary(p => p.Id, p => new ProductSummary { Product = p });
        foreach (var i in items)
        {
            var s = summaries[i.ProductId];
            switch (i.Type)
            {
                case TransactionType.Made:
                    s.Made += i.Quantity;
                    s.FilamentSpent += i.Quantity * i.UnitCost;
                    break;
                case TransactionType.Sold:
                    s.Sold += i.Quantity;
                    s.Gross += i.Quantity * (i.UnitPrice ?? 0m);
                    s.CostOfOutgoing += i.Quantity * i.UnitCost;
                    break;
                case TransactionType.GivenAway:
                    s.GivenAway += i.Quantity;
                    s.CostOfOutgoing += i.Quantity * i.UnitCost;
                    break;
                case TransactionType.Discarded:
                    s.Discarded += i.Quantity;
                    s.CostOfOutgoing += i.Quantity * i.UnitCost;
                    break;
                case TransactionType.Adjustment:
                    s.Adjusted += i.Quantity;
                    break;
                case TransactionType.FailedPrint:
                    // Filament is used up, but nothing enters stock or "total made".
                    s.FailedPrints += i.Quantity;
                    s.FilamentSpent += i.Quantity * i.UnitCost;
                    s.CostOfOutgoing += i.Quantity * i.UnitCost;
                    break;
            }
        }
        return summaries.Values.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// The main chart: products flagged for it, plus categories flagged "show as one row" with
    /// everything inside them (including subcategories) rolled up into that single row.
    /// </summary>
    public async Task<MainChart> GetMainChartAsync()
    {
        var all = await GetSummariesAsync();
        await using var db = await dbFactory.CreateDbContextAsync();
        var categories = await db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id);

        // Outermost rolled-up ancestor of a category, if any.
        Category? RollupFor(int? categoryId)
        {
            Category? found = null;
            var guard = 0;
            for (var id = categoryId; id is int i && categories.TryGetValue(i, out var c) && guard++ < 50; id = c.ParentId)
                if (c.ShowOnMainChart) found = c;
            return found;
        }

        // True when the category or any parent is set to stay off the main chart.
        bool Hidden(int? categoryId)
        {
            var guard = 0;
            for (var id = categoryId; id is int i && categories.TryGetValue(i, out var c) && guard++ < 50; id = c.ParentId)
                if (c.HideFromMainChart) return true;
            return false;
        }

        var rows = new List<ChartRow>();
        var included = new List<ProductSummary>();
        var groups = new Dictionary<int, (Category Cat, List<ProductSummary> Members)>();
        foreach (var s in all)
        {
            if (Hidden(s.Product.CategoryId)) continue;
            if (RollupFor(s.Product.CategoryId) is { } cat)
            {
                if (!groups.TryGetValue(cat.Id, out var g)) groups[cat.Id] = g = (cat, []);
                g.Members.Add(s);
                included.Add(s);
            }
            else if (s.Product.ShowOnMainChart)
            {
                rows.Add(ChartRow.From(s));
                included.Add(s);
            }
        }
        rows.AddRange(groups.Values.Select(g => ChartRow.FromGroup(g.Cat, g.Members)));
        return new MainChart(rows, included);
    }

    /// <summary>
    /// A category's chart: its own products as rows, and each direct subcategory rolled up into one row
    /// (tapping that row opens the subcategory).
    /// </summary>
    public async Task<List<ChartRow>> GetCategoryChartAsync(int categoryId)
    {
        var products = await GetSummariesAsync(categoryId: categoryId);
        await using var db = await dbFactory.CreateDbContextAsync();
        var categories = await db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id);

        // The direct child of categoryId that a product's category sits under.
        Category? ChildFor(int? catId)
        {
            var guard = 0;
            for (var id = catId; id is int i && categories.TryGetValue(i, out var c) && guard++ < 50; id = c.ParentId)
                if (c.ParentId == categoryId) return c;
            return null;
        }

        var rows = new List<ChartRow>();
        var groups = new Dictionary<int, (Category Cat, List<ProductSummary> Members)>();
        foreach (var s in products)
        {
            if (s.Product.CategoryId == categoryId) { rows.Add(ChartRow.From(s)); continue; }
            if (ChildFor(s.Product.CategoryId) is not { } child) continue;
            if (!groups.TryGetValue(child.Id, out var g)) groups[child.Id] = g = (child, []);
            g.Members.Add(s);
        }
        // Empty subcategories still get a row so they can be opened.
        foreach (var c in categories.Values.Where(c => c.ParentId == categoryId && !groups.ContainsKey(c.Id)))
            groups[c.Id] = (c, []);
        rows.AddRange(groups.Values.Select(g => ChartRow.FromGroup(g.Cat, g.Members)));
        return rows;
    }

    public async Task<List<CustomField>> GetCustomFieldsAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.CustomFields.AsNoTracking().OrderBy(f => f.SortOrder).ThenBy(f => f.Name).ToListAsync();
    }

    public async Task<(CustomField? Field, string? Error)> AddCustomFieldAsync(string name, CustomFieldKind kind)
    {
        name = name.Trim();
        if (name.Length is 0 or > 60) return (null, "Give the column a name (up to 60 characters).");
        await using var db = await dbFactory.CreateDbContextAsync();
        if (await db.CustomFields.AnyAsync(f => f.Name == name)) return (null, "A column with that name already exists.");
        var f = new CustomField { Name = name, Kind = kind, SortOrder = (await db.CustomFields.MaxAsync(x => (int?)x.SortOrder) ?? 0) + 1 };
        db.CustomFields.Add(f);
        await db.SaveChangesAsync();
        await notifier.NotifyAsync();
        return (f, null);
    }

    /// <summary>Sets (or clears, when blank) one product's value for a custom column.</summary>
    public async Task<string?> SetFieldValueAsync(int productId, int fieldId, string? value, bool notify = true)
    {
        value = value?.Trim() ?? "";
        await using var db = await dbFactory.CreateDbContextAsync();
        var field = await db.CustomFields.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fieldId);
        if (field is null) return "That column no longer exists.";
        if (field.Kind == CustomFieldKind.Number && value.Length > 0 &&
            !decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out _))
            return $"“{field.Name}” needs a number.";

        var existing = await db.ProductFieldValues.FirstOrDefaultAsync(v => v.ProductId == productId && v.CustomFieldId == fieldId);
        if (value.Length == 0)
        {
            if (existing is not null) db.ProductFieldValues.Remove(existing);
        }
        else if (existing is null)
        {
            db.ProductFieldValues.Add(new ProductFieldValue { ProductId = productId, CustomFieldId = fieldId, Value = value });
        }
        else
        {
            existing.Value = value;
        }
        await db.SaveChangesAsync();
        if (notify) await notifier.NotifyAsync();
        return null;
    }

    public record LineInput(int ProductId, int Quantity, decimal? UnitPrice);

    /// <summary>Records one ledger entry (e.g. a print run or a sale) covering one or more products.</summary>
    public async Task<int> RecordAsync(TransactionType type, DateTime occurredUtc, string? note, IEnumerable<LineInput> lines, bool allowNegative = false)
    {
        var lineList = lines.Where(l => l.Quantity != 0).ToList();
        if (lineList.Count == 0) throw new InvalidOperationException("Add at least one product.");
        if (!allowNegative && type != TransactionType.Adjustment && lineList.Any(l => l.Quantity < 0))
            throw new InvalidOperationException("Quantities must be positive.");

        await using var db = await dbFactory.CreateDbContextAsync();
        var ids = lineList.Select(l => l.ProductId).Distinct().ToList();
        var products = await db.Products.Include(p => p.FilamentType)
            .Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);

        var tx = new InventoryTransaction
        {
            Type = type,
            OccurredUtc = occurredUtc,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
        foreach (var line in lineList)
        {
            var p = products[line.ProductId];
            tx.Items.Add(new TransactionItem
            {
                ProductId = p.Id,
                Quantity = line.Quantity,
                UnitCost = p.UnitCost,
                UnitPrice = type == TransactionType.Sold ? (line.UnitPrice ?? p.Price) : null,
            });
        }
        db.Transactions.Add(tx);
        await db.SaveChangesAsync();
        await notifier.NotifyAsync();
        return tx.Id;
    }

    /// <summary>
    /// One-tap ±1 from the product page. Down on Made/Sold is recorded as a −1 correction entry
    /// (so the ledger still shows what happened); stock-only changes are Adjustments.
    /// </summary>
    public Task<int> StepAsync(int productId, TransactionType type, int delta) =>
        RecordAsync(type, DateTime.UtcNow, delta > 0 ? "Quick +1" : "Quick −1 (correction)",
            [new LineInput(productId, delta, null)], allowNegative: true);

    public async Task DeleteTransactionAsync(int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        // Soft delete: hidden from stock and totals, but kept with who deleted it.
        var tx = await db.Transactions.FirstOrDefaultAsync(t => t.Id == id);
        if (tx is null) return;
        tx.DeletedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await notifier.NotifyAsync();
    }
}
