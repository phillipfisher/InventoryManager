namespace InventoryManager.Data;

/// <summary>Sample data for local development only (never runs in Production).</summary>
public static class DevSeed
{
    // Local development sign-in only. Never created outside Development.
    public const string DemoUsername = "demo";
    public const string DemoPassword = "demo-password";

    public static async Task RunAsync(InventoryDbContext db, InventoryManager.Services.UserService users)
    {
        if (!db.Users.Any()) await users.CreateAsync(DemoUsername, DemoPassword, "Demo User");
        if (db.Products.Any())
        {
            await AddMoreAsync(db);
            return;
        }

        var plaBlack = new FilamentType { Name = "PLA Black", CostPerGram = 0.02m, Notes = "1 kg spool" };
        var plaSilk = new FilamentType { Name = "PLA Silk Gold", CostPerGram = 0.028m };
        var petg = new FilamentType { Name = "PETG Clear", CostPerGram = 0.024m };
        var tpu = new FilamentType { Name = "TPU Red", CostPerGram = 0.035m, Notes = "Flexible, 95A" };
        db.FilamentTypes.AddRange(plaBlack, plaSilk, petg, tpu);

        var keychains = new Category { Name = "Keychains", SortOrder = 1 };
        var animals = new Category { Name = "Animals", Parent = keychains, SortOrder = 1 };
        var letters = new Category { Name = "Letters", Parent = keychains, SortOrder = 2 };
        var desk = new Category { Name = "Desk", SortOrder = 2 };
        var toys = new Category { Name = "Fidget toys", SortOrder = 3 };
        var octopi = new Category { Name = "Octopi", Parent = toys, SortOrder = 1, ShowOnMainChart = true };
        db.Categories.AddRange(keychains, animals, letters, desk, toys, octopi);

        Product P(string name, FilamentType f, decimal g, decimal price, Category c) =>
            new() { Name = name, FilamentType = f, Grams = g, Price = price, Category = c };

        var products = new[]
        {
            P("Cat keychain", plaBlack, 6.5m, 3m, animals),
            P("Dragon keychain", plaSilk, 9m, 5m, animals),
            P("Letter keychain A–Z", plaBlack, 4m, 2m, letters),
            P("Articulated dragon", plaSilk, 48m, 20m, toys),
            P("Flexi octopus", plaBlack, 22m, 8m, octopi),
            P("Fidget spinner", petg, 18m, 6m, toys),
            P("Pen holder", plaBlack, 85m, 12m, desk),
            P("Phone stand", petg, 60m, 10m, desk),
            P("Cable clips (4 pk)", plaBlack, 5m, 2m, desk),
            P("Flexi phone grip", tpu, 14m, 7m, toys),
            P("Mini octopus", plaSilk, 8m, 4m, octopi),
            P("Giant octopus", plaBlack, 70m, 18m, octopi),
        };
        db.Products.AddRange(products);
        await db.SaveChangesAsync();

        var now = DateTime.UtcNow;
        void Tx(TransactionType t, int daysAgo, params (Product p, int q)[] lines)
        {
            var tx = new InventoryTransaction { Type = t, OccurredUtc = now.AddDays(-daysAgo).AddHours(-2) };
            foreach (var (p, q) in lines)
                tx.Items.Add(new TransactionItem
                {
                    ProductId = p.Id, Quantity = q, UnitCost = p.Grams * p.FilamentType!.CostPerGram,
                    UnitPrice = t == TransactionType.Sold ? p.Price : null,
                });
            db.Transactions.Add(tx);
        }

        Tx(TransactionType.Made, 20, (products[0], 20), (products[1], 10), (products[2], 30), (products[4], 8));
        Tx(TransactionType.Made, 14, (products[3], 6), (products[5], 10), (products[6], 4), (products[7], 5), (products[8], 15));
        Tx(TransactionType.Sold, 12, (products[0], 6), (products[2], 9), (products[4], 3));
        Tx(TransactionType.Sold, 7, (products[1], 4), (products[3], 3), (products[7], 2));
        Tx(TransactionType.GivenAway, 6, (products[0], 2));
        Tx(TransactionType.Discarded, 5, (products[3], 1));
        Tx(TransactionType.Made, 10, (products[9], 5), (products[10], 12), (products[11], 3));
        Tx(TransactionType.Sold, 3, (products[10], 4), (products[11], 1));
        Tx(TransactionType.Sold, 2, (products[0], 5), (products[5], 6), (products[8], 15), (products[1], 3));

        db.Expenses.AddRange(
            new Expense { Description = "5 spools PLA Black", Amount = 99.95m, Category = ExpenseCategory.Filament, OccurredUtc = now.AddDays(-25) },
            new Expense { Description = "2 spools Silk Gold", Amount = 55.98m, Category = ExpenseCategory.Filament, OccurredUtc = now.AddDays(-22) },
            new Expense { Description = "Keyring hardware (200)", Amount = 18.50m, Category = ExpenseCategory.Supplies, OccurredUtc = now.AddDays(-21) });
        await db.SaveChangesAsync();
    }

    /// <summary>Extra sample products, added to an existing dev database once (matched by name).</summary>
    private static async Task AddMoreAsync(InventoryDbContext db)
    {
        if (db.Products.Any(p => p.Name == "Rainbow octopus")) return;

        var fil = db.FilamentTypes.ToDictionary(f => f.Name);
        var cat = db.Categories.ToDictionary(c => c.Name);
        FilamentType F(string n) => fil.GetValueOrDefault(n) ?? fil.Values.First();
        Category? C(string n) => cat.GetValueOrDefault(n);

        var extra = new (Product P, int Made, int Sold)[]
        {
            (new() { Name = "Rainbow octopus", FilamentType = F("PLA Silk Gold"), Grams = 30m, Price = 12m, Category = C("Octopi") }, 6, 2),
            (new() { Name = "Glow octopus", FilamentType = F("PLA Black"), Grams = 26m, Price = 10m, Category = C("Octopi") }, 4, 4),
            (new() { Name = "Fox keychain", FilamentType = F("PLA Black"), Grams = 7m, Price = 3m, Category = C("Animals") }, 15, 6),
            (new() { Name = "Initial keychain (custom)", FilamentType = F("PLA Silk Gold"), Grams = 5m, Price = 4m, Category = C("Letters") }, 10, 10),
            (new() { Name = "Headphone hook", FilamentType = F("PETG Clear"), Grams = 40m, Price = 9m, Category = C("Desk") }, 5, 1),
            (new() { Name = "Desk cable tray", FilamentType = F("PETG Clear"), Grams = 120m, Price = 22m, Category = C("Desk") }, 2, 0),
            (new() { Name = "Flexi lizard", FilamentType = F("TPU Red"), Grams = 18m, Price = 7m, Category = C("Fidget toys") }, 8, 3),
            (new() { Name = "Infinity cube", FilamentType = F("PLA Black"), Grams = 35m, Price = 11m, Category = C("Fidget toys") }, 0, 0),
            (new() { Name = "Shelf bracket (test, not on chart)", FilamentType = F("PLA Black"), Grams = 50m, Price = 5m, ShowOnMainChart = false }, 10, 2),
            (new() { Name = "Plant pot (small)", FilamentType = F("PLA Silk Gold"), Grams = 65m, Price = 15m }, 3, 3),
        };
        db.Products.AddRange(extra.Select(e => e.P));
        await db.SaveChangesAsync();

        var now = DateTime.UtcNow;
        var made = new InventoryTransaction { Type = TransactionType.Made, OccurredUtc = now.AddDays(-4), Note = "Sample batch" };
        var sold = new InventoryTransaction { Type = TransactionType.Sold, OccurredUtc = now.AddDays(-1), Note = "Sample sale" };
        foreach (var (p, m, so) in extra)
        {
            var cost = p.Grams * p.FilamentType!.CostPerGram;
            if (m > 0) made.Items.Add(new TransactionItem { ProductId = p.Id, Quantity = m, UnitCost = cost });
            if (so > 0) sold.Items.Add(new TransactionItem { ProductId = p.Id, Quantity = so, UnitCost = cost, UnitPrice = p.Price });
        }
        db.Transactions.AddRange(made, sold);
        await db.SaveChangesAsync();
    }
}
