using System.ComponentModel.DataAnnotations;

namespace InventoryManager.Data;

/// <summary>Records who created and last changed a row. Filled in automatically on save.</summary>
public interface IAudited
{
    DateTime CreatedUtc { get; set; }
    int? CreatedByUserId { get; set; }
    DateTime UpdatedUtc { get; set; }
    int? UpdatedByUserId { get; set; }
}

/// <summary>Rows that are hidden rather than erased when deleted, so the audit trail survives.</summary>
public interface ISoftDeletable
{
    DateTime? DeletedUtc { get; set; }
    int? DeletedByUserId { get; set; }
}

public abstract class AuditedEntity : IAudited
{
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public int? CreatedByUserId { get; set; }
    public User? CreatedBy { get; set; }
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public int? UpdatedByUserId { get; set; }
    public User? UpdatedBy { get; set; }
}

public class User
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Username { get; set; } = "";

    [MaxLength(100)]
    public string? DisplayName { get; set; }

    [Required]
    public string PasswordHash { get; set; } = "";

    /// <summary>Changes whenever the password changes or the account is disabled; signs out old sessions.</summary>
    [Required, MaxLength(64)]
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");

    public bool IsActive { get; set; } = true;

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginUtc { get; set; }

    public string Label => string.IsNullOrWhiteSpace(DisplayName) ? Username : DisplayName;
}

public class FilamentType : AuditedEntity
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    /// <summary>Dollars per gram of filament.</summary>
    [Range(0, 1000)]
    public decimal CostPerGram { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    public List<Product> Products { get; set; } = [];
}

public class Product : AuditedEntity
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = "";

    [MaxLength(2000)]
    public string? Description { get; set; }

    /// <summary>File name of the photo inside {DataDirectory}/photos.</summary>
    [MaxLength(100)]
    public string? PhotoFileName { get; set; }

    public int? FilamentTypeId { get; set; }
    public FilamentType? FilamentType { get; set; }

    /// <summary>Grams of filament used to print one unit.</summary>
    [Range(0, 100000)]
    public decimal Grams { get; set; }

    /// <summary>Price one unit is sold for.</summary>
    [Range(0, 1000000)]
    public decimal Price { get; set; }

    /// <summary>Whether the product appears on the main chart (it can live only in a category).</summary>
    public bool ShowOnMainChart { get; set; } = true;

    public bool IsArchived { get; set; }

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    public List<TransactionItem> TransactionItems { get; set; } = [];

    /// <summary>Values for user-defined chart columns.</summary>
    public List<ProductFieldValue> FieldValues { get; set; } = [];

    /// <summary>Estimated filament cost to print one unit, at today's filament price.</summary>
    public decimal UnitCost => Math.Round(Grams * (FilamentType?.CostPerGram ?? 0m), 4);
}

/// <summary>
/// A product category. Categories nest: a category with a ParentId is a subcategory.
/// </summary>
public class Category : AuditedEntity
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    /// <summary>Optional picture, file name inside {DataDirectory}/photos.</summary>
    [MaxLength(100)]
    public string? PhotoFileName { get; set; }

    public int? ParentId { get; set; }
    public Category? Parent { get; set; }
    public List<Category> Children { get; set; } = [];

    public int SortOrder { get; set; }

    /// <summary>Show this category on the main chart as one combined row (its products are rolled up).</summary>
    public bool ShowOnMainChart { get; set; }

    /// <summary>Keeps everything in this category (and its subcategories) off the main chart and out of Totals.</summary>
    public bool HideFromMainChart { get; set; }

    public List<Product> Products { get; set; } = [];
}

public enum CustomFieldKind
{
    Text = 1,
    Number = 2,
}

/// <summary>A user-defined chart column (e.g. "Color", "Print time"), filled in per product.</summary>
public class CustomField : AuditedEntity
{
    public int Id { get; set; }

    [Required, MaxLength(60)]
    public string Name { get; set; } = "";

    public CustomFieldKind Kind { get; set; } = CustomFieldKind.Text;

    public int SortOrder { get; set; }

    public List<ProductFieldValue> Values { get; set; } = [];
}

public class ProductFieldValue : AuditedEntity
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public int CustomFieldId { get; set; }
    public CustomField CustomField { get; set; } = null!;

    [MaxLength(500)]
    public string Value { get; set; } = "";
}

public enum SectionRule
{
    PriceRange = 1,
    StockRange = 2,
    GramsRange = 3,
    CostRange = 4,
    SoldRange = 5,
    MadeRange = 6,
    Filament = 7,
    /// <summary>Products chosen by hand.</summary>
    Picked = 8,
}

/// <summary>A user-defined section: products matching a rule (a range, a filament) or picked by hand.</summary>
public class Section : AuditedEntity
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    public SectionRule Rule { get; set; } = SectionRule.PriceRange;

    /// <summary>Inclusive lower bound for range rules (null = no minimum).</summary>
    public decimal? Min { get; set; }

    /// <summary>Inclusive upper bound for range rules (null = no maximum).</summary>
    public decimal? Max { get; set; }

    public int? FilamentTypeId { get; set; }
    public FilamentType? FilamentType { get; set; }

    [MaxLength(100)]
    public string? PhotoFileName { get; set; }

    public int SortOrder { get; set; }

    /// <summary>Members when <see cref="Rule"/> is <see cref="SectionRule.Picked"/>.</summary>
    public List<Product> Products { get; set; } = [];
}

public enum TransactionType
{
    /// <summary>Printed; adds stock.</summary>
    Made = 1,
    /// <summary>Sold; removes stock and records revenue.</summary>
    Sold = 2,
    /// <summary>Given away for free; removes stock.</summary>
    GivenAway = 3,
    /// <summary>Thrown away / failed; removes stock.</summary>
    Discarded = 4,
    /// <summary>Count correction; quantity may be positive or negative.</summary>
    Adjustment = 5,
    /// <summary>A print that failed: uses filament, but never enters stock or "total made".</summary>
    FailedPrint = 6,
}

public class InventoryTransaction : AuditedEntity, ISoftDeletable
{
    public int Id { get; set; }
    public TransactionType Type { get; set; }
    public DateTime OccurredUtc { get; set; } = DateTime.UtcNow;

    [MaxLength(1000)]
    public string? Note { get; set; }

    public DateTime? DeletedUtc { get; set; }
    public int? DeletedByUserId { get; set; }
    public User? DeletedBy { get; set; }

    public List<TransactionItem> Items { get; set; } = [];
}

public class TransactionItem
{
    public int Id { get; set; }

    public int TransactionId { get; set; }
    public InventoryTransaction Transaction { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    /// <summary>Always positive, except for <see cref="TransactionType.Adjustment"/> where the sign is the direction.</summary>
    public int Quantity { get; set; }

    /// <summary>Sale price per unit at the time of the transaction (Sold only).</summary>
    public decimal? UnitPrice { get; set; }

    /// <summary>Filament cost per unit at the time of the transaction.</summary>
    public decimal UnitCost { get; set; }
}

public enum ExpenseCategory
{
    Filament = 1,
    Equipment = 2,
    Supplies = 3,
    Other = 99,
}

/// <summary>Money spent outside the product ledger: filament spools, printers, parts, packaging...</summary>
public class Expense : AuditedEntity, ISoftDeletable
{
    public int Id { get; set; }

    public DateTime OccurredUtc { get; set; } = DateTime.UtcNow;

    public ExpenseCategory Category { get; set; } = ExpenseCategory.Filament;

    [Required, MaxLength(200)]
    public string Description { get; set; } = "";

    [Range(0.01, 1000000)]
    public decimal Amount { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }

    public DateTime? DeletedUtc { get; set; }
    public int? DeletedByUserId { get; set; }
    public User? DeletedBy { get; set; }
}
