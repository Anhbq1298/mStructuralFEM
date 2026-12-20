using Structural.Analysis.Results;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class MemberResultsViewModel
{
    public sealed record Category(string Family, string CategoryName, int Objects, int Elements, int Review, MemberInfo[] Rows);

    public MemberResultsViewModel(Study study)
    {
        var list = MemberCatalog.Classify(study.Model);
        var categories = new List<Category>();
        void Add(string family, string title, IEnumerable<MemberInfo> selection)
        {
            var rows = selection.ToArray();
            categories.Add(new(family, title, rows.Length, rows.Sum(x => x.Elements), rows.Count(x => x.Role == MemberRole.Review), rows));
        }
        Add("All", "All members", list);
        foreach (var family in Enum.GetValues<MemberFamily>())
        {
            var familyRows = list.Where(m => m.Family == family).ToArray();
            Add(family.ToString(), "All " + family.ToString().ToLowerInvariant() + "s", familyRows);
            MemberRole[] roles = family == MemberFamily.Frame ? [MemberRole.Beam, MemberRole.Column, MemberRole.Brace] : [MemberRole.Floor, MemberRole.Wall];
            foreach (var role in roles) Add(family.ToString(), role.ToString(), familyRows.Where(m => m.Role == role));
        }
        if (categories[0].Review > 0) Add("All", "Needs review", list.Where(m => m.Role == MemberRole.Review));
        Categories = categories;
        Select(categories[0], "");
    }

    public IReadOnlyList<Category> Categories { get; }
    public Category? Selected { get; private set; }
    public MemberInfo[] Visible { get; private set; } = [];
    public string Caption => $"{Visible.Length:N0} objects   /   {Visible.Sum(x => x.Elements):N0} elements";

    public void Select(Category group, string filter)
    {
        Selected = group;
        string query = filter.Trim();
        Visible = group.Rows.Where(m => string.Join(" ", m.Label, m.Story, m.Section).Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    public static string Description(MemberInfo? selected) => selected == null
        ? "Select a category, then a member to highlight it."
        : $"{selected.Label}  \u00B7  {selected.Story}  \u00B7  {selected.Orientation}  \u00B7  {selected.Elements} elements";
}
