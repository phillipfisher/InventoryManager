using InventoryManager.Services;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Data;

public class InventoryDbContext(DbContextOptions<InventoryDbContext> options, CurrentUser? currentUser = null) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<FilamentType> FilamentTypes => Set<FilamentType>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<InventoryTransaction> Transactions => Set<InventoryTransaction>();
    public DbSet<TransactionItem> TransactionItems => Set<TransactionItem>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Section> Sections => Set<Section>();
    public DbSet<CustomField> CustomFields => Set<CustomField>();
    public DbSet<ProductFieldValue> ProductFieldValues => Set<ProductFieldValue>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.Property(u => u.Username).UseCollation("NOCASE");
            e.HasIndex(u => u.Username).IsUnique();
        });

        b.Entity<FilamentType>(e =>
        {
            e.HasIndex(f => f.Name).IsUnique();
            Audit(e);
        });

        b.Entity<Product>(e =>
        {
            e.HasIndex(p => p.Name);
            e.HasOne(p => p.FilamentType).WithMany(f => f.Products)
                .HasForeignKey(p => p.FilamentTypeId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(p => p.Category).WithMany(c => c.Products)
                .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.SetNull);
            Audit(e);
        });

        b.Entity<Category>(e =>
        {
            e.HasIndex(c => new { c.ParentId, c.Name }).IsUnique();
            e.HasOne(c => c.Parent).WithMany(c => c.Children)
                .HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
            Audit(e);
        });

        b.Entity<InventoryTransaction>(e =>
        {
            e.ToTable("Transactions");
            e.HasIndex(t => t.OccurredUtc);
            e.HasMany(t => t.Items).WithOne(i => i.Transaction)
                .HasForeignKey(i => i.TransactionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(t => t.DeletedBy).WithMany().HasForeignKey(t => t.DeletedByUserId).OnDelete(DeleteBehavior.SetNull);
            e.HasQueryFilter(t => t.DeletedUtc == null);
            Audit(e);
        });

        b.Entity<TransactionItem>(e =>
        {
            // Products with history are archived, never deleted.
            e.HasOne(i => i.Product).WithMany(p => p.TransactionItems)
                .HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(i => i.Transaction.DeletedUtc == null);
        });

        b.Entity<CustomField>(e =>
        {
            e.HasIndex(f => f.Name).IsUnique();
            e.HasMany(f => f.Values).WithOne(v => v.CustomField)
                .HasForeignKey(v => v.CustomFieldId).OnDelete(DeleteBehavior.Cascade);
            Audit(e);
        });

        b.Entity<ProductFieldValue>(e =>
        {
            e.HasIndex(v => new { v.ProductId, v.CustomFieldId }).IsUnique();
            e.HasOne(v => v.Product).WithMany(p => p.FieldValues)
                .HasForeignKey(v => v.ProductId).OnDelete(DeleteBehavior.Cascade);
            Audit(e);
        });

        b.Entity<Section>(e =>
        {
            e.HasOne(x => x.FilamentType).WithMany().HasForeignKey(x => x.FilamentTypeId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(x => x.Products).WithMany().UsingEntity(j => j.ToTable("SectionProducts"));
            Audit(e);
        });

        b.Entity<Expense>(e =>
        {
            e.HasIndex(x => x.OccurredUtc);
            e.HasOne(x => x.DeletedBy).WithMany().HasForeignKey(x => x.DeletedByUserId).OnDelete(DeleteBehavior.SetNull);
            e.HasQueryFilter(x => x.DeletedUtc == null);
            Audit(e);
        });
    }

    private static void Audit<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> e) where T : AuditedEntity
    {
        e.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
        e.HasOne(x => x.UpdatedBy).WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.SetNull);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var userId = currentUser is null ? null : await currentUser.GetIdAsync();

        foreach (var entry in ChangeTracker.Entries<IAudited>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedUtc = now;
                entry.Entity.CreatedByUserId ??= userId;
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Entity.UpdatedUtc = now;
                entry.Entity.UpdatedByUserId = userId ?? entry.Entity.UpdatedByUserId;
            }
        }
        foreach (var entry in ChangeTracker.Entries<ISoftDeletable>())
        {
            if (entry.State == EntityState.Modified && entry.Entity.DeletedUtc is not null && entry.Entity.DeletedByUserId is null)
                entry.Entity.DeletedByUserId = userId;
        }
        return await base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges() =>
        throw new NotSupportedException("Use SaveChangesAsync so audit fields are filled in.");
}
