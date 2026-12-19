namespace InventoryManager.Components.Layout;

public record NavItem(string Href, string Label, string Icon, bool ExactMatch = false, bool InTabBar = false);

/// <summary>Single source of truth for navigation: all items in the desktop sidebar, flagged ones in the phone tab bar.</summary>
public static class NavItems
{
    public static readonly IReadOnlyList<NavItem> All =
    [
        new("", "Home", "home", ExactMatch: true, InTabBar: true),
        new("chart", "Chart", "chart", InTabBar: true),
        new("log", "Log", "plus", InTabBar: true),
        new("categories", "Categories", "folder"),
        new("sections", "Sections", "grid"),
        new("totals", "Totals", "sum", InTabBar: true),
        new("expenses", "Expenses", "receipt"),
        new("history", "History", "clock"),
        new("settings", "Settings", "more", InTabBar: true),
    ];
}
