using ClipboardManager.Data;
using ClipboardManager.Models;
using Microsoft.EntityFrameworkCore;

namespace ClipboardManager.Services;

public class GroupService(ClipboardDbContext factory)
{
    public List<ClipGroup> GetAll() { using var db = factory.Create(); return db.Groups.AsNoTracking().OrderBy(g => g.SortOrder).ThenBy(g => g.Name).ToList(); }
    private static string Validate(string name)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 200) throw new ArgumentException(LocalizationManager.Instance["Error_GroupNameLength"]);
        return name;
    }
    public ClipGroup Create(string name)
    {
        name = Validate(name); using var db = factory.Create();
        var existing = db.Groups.FirstOrDefault(g => g.Name.ToLower() == name.ToLower());
        if (existing != null) return existing;
        var group = new ClipGroup { Name = name, SortOrder = (db.Groups.Max(g => (int?)g.SortOrder) ?? 0) + 1 };
        db.Groups.Add(group); db.SaveChanges(); return group;
    }
    public void Rename(int groupId, string newName)
    {
        newName = Validate(newName); using var db = factory.Create();
        if (db.Groups.Any(g => g.Id != groupId && g.Name.ToLower() == newName.ToLower())) throw new ArgumentException(LocalizationManager.Instance["Error_GroupNameExists"]);
        db.Groups.Where(g => g.Id == groupId).ExecuteUpdate(s => s.SetProperty(g => g.Name, newName));
    }
    public void Delete(int groupId) { using var db = factory.Create(); db.Groups.Where(g => g.Id == groupId).ExecuteDelete(); }
    public void MoveClipToGroup(int clipId, int? groupId) { using var db = factory.Create(); db.Clips.Where(c => c.Id == clipId).ExecuteUpdate(s => s.SetProperty(c => c.GroupId, groupId)); }
    public Dictionary<int, int> GetClipCounts() { using var db = factory.Create(); return db.Clips.Where(c => c.GroupId != null).GroupBy(c => c.GroupId!.Value).Select(g => new { Id = g.Key, Count = g.Count() }).ToDictionary(g => g.Id, g => g.Count); }
}
