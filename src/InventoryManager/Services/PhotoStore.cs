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

    /// <summary>File extension for a supported image, judged by its first bytes; null if it isn't one.</summary>
    public static string? SniffExtension(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
        if (b.Length >= 8 && b[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }

    public static string ContentType(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "image/jpeg",
    };

    public static string Url(string? fileName) => fileName is null ? "" : $"photos/{fileName}";
}
