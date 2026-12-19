namespace InventoryManager.Services;

/// <summary>Stores product photos as files under {DataDirectory}/photos.</summary>
public sealed class PhotoStore(string directory)
{
    public string Directory { get; } = directory;

    public async Task<string> SaveAsync(Stream image, string extension = ".jpg")
    {
        System.IO.Directory.CreateDirectory(Directory);
        var name = $"{Guid.NewGuid():N}{extension}";
        await using var file = File.Create(Path.Combine(Directory, name));
        await image.CopyToAsync(file);
        return name;
    }

    public void Delete(string? fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return;
        var path = Path.Combine(Directory, Path.GetFileName(fileName));
        if (File.Exists(path)) File.Delete(path);
    }

    public static string Url(string? fileName) => fileName is null ? "" : $"photos/{fileName}";
}
