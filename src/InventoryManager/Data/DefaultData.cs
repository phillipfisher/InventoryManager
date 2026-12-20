using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Data;

/// <summary>Starter data for a brand-new database, so the app is usable before anything is set up.</summary>
public static class DefaultData
{
    /// <summary>
    /// Adds common filament types (rough per-gram prices; edit them in Settings) when the database has
    /// none and no products yet — i.e. a fresh install. Deleting them later won't bring them back.
    /// </summary>
    public static async Task EnsureFilamentTypesAsync(InventoryDbContext db)
    {
        if (await db.FilamentTypes.AnyAsync() || await db.Products.AnyAsync()) return;
        db.FilamentTypes.AddRange(
            new FilamentType { Name = "PLA", CostPerGram = 0.020m, Notes = "≈ $20 per 1 kg spool — edit to match yours" },
            new FilamentType { Name = "PLA Silk", CostPerGram = 0.025m, Notes = "≈ $25 per 1 kg spool — edit to match yours" },
            new FilamentType { Name = "PETG", CostPerGram = 0.022m, Notes = "≈ $22 per 1 kg spool — edit to match yours" },
            new FilamentType { Name = "TPU", CostPerGram = 0.030m, Notes = "≈ $30 per 1 kg spool — edit to match yours" });
        await db.SaveChangesAsync();
    }
}
