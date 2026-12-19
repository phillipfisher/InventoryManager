using InventoryManager.Data;

namespace InventoryManager.Services;

/// <summary>Flattens categories into display order (parent, then its children, indented).</summary>
public static class CategoryTree
{
    public record Node(Category Category, int Depth, string Path);

    public static List<Node> Flatten(IEnumerable<Category> categories)
    {
        var list = categories.ToList();
        var byParent = list.ToLookup(c => c.ParentId);
        var result = new List<Node>();
        void Walk(int? parentId, int depth, string prefix)
        {
            foreach (var c in byParent[parentId].OrderBy(c => c.SortOrder).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
            {
                var path = prefix.Length == 0 ? c.Name : $"{prefix} › {c.Name}";
                result.Add(new Node(c, depth, path));
                if (depth < 20) Walk(c.Id, depth + 1, path);
            }
        }
        Walk(null, 0, "");
        return result;
    }

    /// <summary>The category and all of its descendants.</summary>
    public static HashSet<int> Subtree(IEnumerable<Category> categories, int rootId)
    {
        var list = categories.ToList();
        var ids = new HashSet<int> { rootId };
        bool added;
        do
        {
            added = false;
            foreach (var c in list)
                if (c.ParentId is int p && ids.Contains(p) && ids.Add(c.Id)) added = true;
        } while (added);
        return ids;
    }

    public static string Indent(int depth) => depth == 0 ? "" : new string('\u00A0', depth * 4) + "↳ ";
}
