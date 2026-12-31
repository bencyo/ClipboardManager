namespace ClipboardManager.Models;

/// <summary>
/// A group/folder for organizing clipboard entries.
/// </summary>
public class ClipGroup
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public ICollection<ClipEntry> Clips { get; set; } = new List<ClipEntry>();

    public override string ToString() => Name;
}
