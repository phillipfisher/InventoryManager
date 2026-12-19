using System.Globalization;
using InventoryManager.Data;

namespace InventoryManager.Services;

/// <summary>One row of a chart: either a single product or a category rolled up into one line.</summary>
public sealed class ChartRow
{
    public required string Key { get; init; }
    public required string Href { get; init; }
    public bool IsGroup { get; init; }
    public int ItemCount { get; init; } = 1;
    public string Name { get; init; } = "";
    public string? PhotoFileName { get; init; }
    public string Filament { get; init; } = "–";

    public string GramsText { get; init; } = "";
    public decimal GramsSort { get; init; }
    public string CostText { get; init; } = "";
    public decimal CostSort { get; init; }
    public string PriceText { get; init; } = "";
    public decimal PriceSort { get; init; }

    /// <summary>Custom column values keyed by CustomField id (product rows only).</summary>
    public IReadOnlyDictionary<int, string> Fields { get; init; } = new Dictionary<int, string>();

    /// <summary>Set for product rows; null for rolled-up category rows.</summary>
    public int? ProductId { get; init; }

    public int InStock { get; init; }
    public int Sold { get; init; }
    public int Made { get; init; }

    public static ChartRow From(ProductSummary s) => new()
    {
        Key = $"p{s.Id}",
        Href = $"products/{s.Id}",
        ProductId = s.Id,
        Fields = s.Product.FieldValues.ToDictionary(v => v.CustomFieldId, v => v.Value),
        Name = s.Name,
        PhotoFileName = s.Product.PhotoFileName,
        Filament = s.Product.FilamentType?.Name ?? "–",
        GramsText = Fmt.Grams(s.Grams), GramsSort = s.Grams,
        CostText = Fmt.Money(s.UnitCost), CostSort = s.UnitCost,
        PriceText = Fmt.Money(s.Price), PriceSort = s.Price,
        InStock = s.InStock, Sold = s.Sold, Made = s.Made,
    };

    public static ChartRow FromGroup(Category c, IReadOnlyList<ProductSummary> members)
    {
        var gramsAvg = Avg(members.Select(m => m.Grams));
        var costAvg = Avg(members.Select(m => m.UnitCost));
        var priceAvg = Avg(members.Select(m => m.Price));
        var filaments = members.Select(m => m.Product.FilamentType?.Name).Where(n => n is not null).Distinct().ToList();
        return new ChartRow
        {
            Key = $"c{c.Id}",
            Href = $"categories/{c.Id}",
            IsGroup = true,
            ItemCount = members.Count,
            Name = c.Name,
            PhotoFileName = c.PhotoFileName ?? members.Select(m => m.Product.PhotoFileName).FirstOrDefault(f => f is not null),
            Filament = filaments.Count switch { 0 => "–", 1 => filaments[0]!, _ => "Mixed" },
            // Per-unit figures are the plain average of the products in the category;
            // stock, sold and made below are totals.
            GramsSort = gramsAvg, GramsText = Fmt.Grams(Math.Round(gramsAvg, 2)),
            CostSort = costAvg, CostText = Fmt.Money(costAvg),
            PriceSort = priceAvg, PriceText = Fmt.Money(priceAvg),
            InStock = members.Sum(m => m.InStock),
            Sold = members.Sum(m => m.Sold),
            Made = members.Sum(m => m.Made),
        };
    }

    private static decimal Avg(IEnumerable<decimal> v) => v.DefaultIfEmpty(0).Average();
}

/// <summary>What the main chart shows, plus the products behind it (used for totals).</summary>
public sealed record MainChart(List<ChartRow> Rows, List<ProductSummary> Products);
