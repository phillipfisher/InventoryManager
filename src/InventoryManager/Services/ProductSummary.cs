using InventoryManager.Data;

namespace InventoryManager.Services;

/// <summary>A product with all of its calculated stock and money figures.</summary>
public sealed class ProductSummary
{
    public required Product Product { get; init; }

    public int Made { get; set; }
    public int Sold { get; set; }
    public int GivenAway { get; set; }
    public int Discarded { get; set; }
    public int Adjusted { get; set; }
    public int FailedPrints { get; set; }

    public int InStock => Made - Sold - GivenAway - Discarded + Adjusted;

    /// <summary>Sum of quantity × sale price on Sold transactions.</summary>
    public decimal Gross { get; set; }

    /// <summary>Filament cost of everything that left inventory (sold, given away, discarded) plus failed prints.</summary>
    public decimal CostOfOutgoing { get; set; }

    /// <summary>Filament cost of everything printed, failed prints included.</summary>
    public decimal FilamentSpent { get; set; }

    public decimal Net => Gross - CostOfOutgoing;
    public decimal GramsUsed => Product.Grams * (Made + FailedPrints);

    public int Id => Product.Id;
    public string Name => Product.Name;
    public decimal Grams => Product.Grams;
    public decimal Price => Product.Price;
    public decimal UnitCost => Product.UnitCost;
}

public sealed class InventoryTotals
{
    public int Made { get; init; }
    public int InStock { get; init; }
    public int Sold { get; init; }
    public int GivenAway { get; init; }
    public int Discarded { get; init; }
    public int FailedPrints { get; init; }
    public decimal GramsUsed { get; init; }
    public decimal FilamentSpent { get; init; }
    public decimal Gross { get; init; }
    public decimal Net { get; init; }
    public decimal StockValue { get; init; }

    public static InventoryTotals From(IEnumerable<ProductSummary> rows)
    {
        var list = rows.ToList();
        return new InventoryTotals
        {
            Made = list.Sum(r => r.Made),
            InStock = list.Sum(r => r.InStock),
            Sold = list.Sum(r => r.Sold),
            GivenAway = list.Sum(r => r.GivenAway),
            Discarded = list.Sum(r => r.Discarded),
            FailedPrints = list.Sum(r => r.FailedPrints),
            GramsUsed = list.Sum(r => r.GramsUsed),
            FilamentSpent = list.Sum(r => r.FilamentSpent),
            Gross = list.Sum(r => r.Gross),
            Net = list.Sum(r => r.Net),
            StockValue = list.Sum(r => Math.Max(0, r.InStock) * r.Price),
        };
    }
}
