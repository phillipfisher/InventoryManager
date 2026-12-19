using InventoryManager.Data;

namespace InventoryManager.Services;

/// <summary>How custom sections match products, and how their rules are described.</summary>
public static class SectionRules
{
    public static bool IsRange(SectionRule r) => r is not (SectionRule.Filament or SectionRule.Picked);

    public static string RuleLabel(SectionRule r) => r switch
    {
        SectionRule.PriceRange => "Price range",
        SectionRule.StockRange => "Stock range",
        SectionRule.GramsRange => "Grams range",
        SectionRule.CostRange => "Cost range",
        SectionRule.SoldRange => "Sold range",
        SectionRule.MadeRange => "Total made range",
        SectionRule.Filament => "Filament type",
        SectionRule.Picked => "Pick products by hand",
        _ => r.ToString(),
    };

    private static bool IsMoney(SectionRule r) => r is SectionRule.PriceRange or SectionRule.CostRange;

    public static string Format(SectionRule r, decimal v) => r switch
    {
        _ when IsMoney(r) => Fmt.Money(v),
        SectionRule.GramsRange => Fmt.Grams(v),
        _ => v.ToString("0.##"),
    };

    public static string Describe(Section s) => s.Rule switch
    {
        SectionRule.Filament => $"Filament: {s.FilamentType?.Name ?? "–"}",
        SectionRule.Picked => $"{s.Products.Count} picked products",
        _ => $"{RuleLabel(s.Rule).Replace(" range", "")} {RangeText(s)}",
    };

    public static string RangeText(Section s) => (s.Min, s.Max) switch
    {
        (null, null) => "any",
        ({ } a, null) => $"{Format(s.Rule, a)}+",
        (null, { } b) => $"up to {Format(s.Rule, b)}",
        ({ } a, { } b) => $"{Format(s.Rule, a)}–{Format(s.Rule, b)}",
    };

    public static bool Matches(Section s, ProductSummary p)
    {
        decimal v;
        switch (s.Rule)
        {
            case SectionRule.Filament: return s.FilamentTypeId is not null && p.Product.FilamentTypeId == s.FilamentTypeId;
            case SectionRule.Picked: return s.Products.Any(x => x.Id == p.Id);
            case SectionRule.PriceRange: v = p.Price; break;
            case SectionRule.StockRange: v = p.InStock; break;
            case SectionRule.GramsRange: v = p.Grams; break;
            case SectionRule.CostRange: v = p.UnitCost; break;
            case SectionRule.SoldRange: v = p.Sold; break;
            case SectionRule.MadeRange: v = p.Made; break;
            default: return false;
        }
        return (s.Min is null || v >= s.Min) && (s.Max is null || v <= s.Max);
    }
}
