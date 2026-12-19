using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Content.Shared.Clothing.Loadouts.Prototypes;
using Content.Shared.Customization.Systems;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Sequence;
using Robust.Shared.Serialization.Markdown.Value;

namespace Content.Shared._Sirius.Administration.LoadoutEditor;

// #Sirius Add: shared YAML generation for loadout editor runtime overrides.
// Used by the server (new prototypes) and by the client (prototypes created from editor state).
public static class LoadoutEditorYaml
{
    public static string Esc(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    public static string Category(string id)
    {
        return $"- type: loadoutCategory\n  id: \"{Esc(id)}\"\n";
    }

    // #Sirius Fix: LoadString only stores raw YAML; without ReloadPrototypes the new ID has no
    // indexable instance, so GetNewState()/HasIndex() never saw newly created loadouts.
    public static void LoadRuntime(IPrototypeManager proto, string yaml)
    {
        var changed = new Dictionary<Type, HashSet<string>>();
        proto.LoadString(yaml, true, changed);
        proto.ReloadPrototypes(changed);
    }

    // #Sirius Add: remove a runtime prototype. The YAML on disk stays untouched.
    public static void RemoveRuntime(IPrototypeManager proto, string id)
    {
        proto.RemoveString($"- type: loadout\n  id: \"{Esc(id)}\"\n");
    }

    // #Sirius Add: single application path for editor changes, shared by server persistence and client sync.
    // Unmanaged requirements (species/trait/sponsor/inverted restrictions) are preserved.
    public static void ApplyInfo(
        IPrototypeManager proto,
        LoadoutPrototype target,
        LoadoutEditorEuiState.LoadoutEditorItemInfo info)
    {
        target.Category = info.Category;
        target.DisplayName = (info.DisplayName ?? string.Empty).Trim();
        target.Cost = Math.Clamp(info.Cost, 0, 1000);
        target.Order = Math.Clamp(info.Order, -10000, 10000);
        target.MaxLimit = Math.Clamp(info.MaxLimit, 1, 100);
        target.Exclusive = info.Exclusive;
        target.Items = info.Items
            .Where(i => !string.IsNullOrWhiteSpace(i) && proto.HasIndex<EntityPrototype>(i))
            .Distinct()
            .Select(i => new ProtoId<EntityPrototype>(i))
            .ToList();
        target.Requirements = BuildManagedRequirements(info, target.Requirements);
    }

    public static string Loadout(LoadoutEditorEuiState.LoadoutEditorItemInfo info)
    {
        var sb = new StringBuilder();
        sb.AppendLine("- type: loadout");
        sb.AppendLine($"  id: \"{Esc(info.Id)}\"");
        sb.AppendLine($"  category: \"{Esc(info.Category)}\"");
        if (!string.IsNullOrWhiteSpace(info.DisplayName))
            sb.AppendLine($"  displayName: \"{Esc(info.DisplayName)}\"");
        sb.AppendLine($"  cost: {Math.Clamp(info.Cost, 0, 1000)}");
        sb.AppendLine($"  order: {Math.Clamp(info.Order, -10000, 10000)}");
        sb.AppendLine($"  maxLimit: {Math.Max(1, info.MaxLimit)}");
        sb.AppendLine($"  exclusive: {(info.Exclusive ? "true" : "false")}");

        if (info.Items.Count == 0)
        {
            sb.AppendLine("  items: []");
        }
        else
        {
            sb.AppendLine("  items:");
            foreach (var item in info.Items.Distinct())
                sb.AppendLine($"    - \"{Esc(item)}\"");
        }

        AppendManagedRequirements(sb, info);
        return sb.ToString();
    }

    private static void AppendManagedRequirements(StringBuilder sb, LoadoutEditorEuiState.LoadoutEditorItemInfo info)
    {
        var hasManaged = info.JobIds.Count > 0
                         || info.DepartmentIds.Count > 0
                         || info.MinDepartmentHours > 0
                         || info.SpeciesIds.Count > 0 // #Sirius Add
                         || info.WhitelistedRequired;

        if (!hasManaged)
        {
            sb.AppendLine("  requirements: []");
            return;
        }

        sb.AppendLine("  requirements:");

        if (info.JobIds.Count > 0)
        {
            sb.AppendLine("  - !type:CharacterJobRequirement");
            sb.AppendLine("    jobs:");
            foreach (var job in info.JobIds.Distinct())
                sb.AppendLine($"      - \"{Esc(job)}\"");
        }

        if (info.DepartmentIds.Count > 0)
        {
            sb.AppendLine("  - !type:CharacterDepartmentRequirement");
            sb.AppendLine("    departments:");
            foreach (var dep in info.DepartmentIds.Distinct())
                sb.AppendLine($"      - \"{Esc(dep)}\"");
        }

        if (info.MinDepartmentHours > 0 && !string.IsNullOrWhiteSpace(info.DepartmentTimeDepartment))
        {
            sb.AppendLine("  - !type:CharacterDepartmentTimeRequirement");
            sb.AppendLine($"    department: \"{Esc(info.DepartmentTimeDepartment)}\"");
            sb.AppendLine($"    min: {(int) TimeSpan.FromHours(info.MinDepartmentHours).TotalSeconds}");
        }

        if (info.SpeciesIds.Count > 0)
        {
            sb.AppendLine("  - !type:CharacterSpeciesRequirement");
            sb.AppendLine("    species:");
            foreach (var sp in info.SpeciesIds.Distinct())
                sb.AppendLine($"      - \"{Esc(sp)}\"");
        }

        if (info.WhitelistedRequired)
            sb.AppendLine("  - !type:CharacterWhitelistRequirement");
    }

    // #Sirius Add: rebuild only the restrictions this editor owns, preserving everything else.
    public static List<CharacterRequirement> BuildManagedRequirements(
        LoadoutEditorEuiState.LoadoutEditorItemInfo info,
        List<CharacterRequirement>? existing)
    {
        var reqs = new List<CharacterRequirement>();

        if (existing != null)
        {
            foreach (var req in existing)
            {
                if (IsManaged(req))
                    continue;
                reqs.Add(req);
            }
        }

        if (info.JobIds.Count > 0)
        {
            reqs.Add(new CharacterJobRequirement
            {
                Jobs = info.JobIds.Distinct().Select(j => (ProtoId<JobPrototype>) j).ToList(),
            });
        }

        if (info.DepartmentIds.Count > 0)
        {
            reqs.Add(new CharacterDepartmentRequirement
            {
                Departments = info.DepartmentIds.Distinct()
                    .Select(d => (ProtoId<DepartmentPrototype>) d).ToList(),
            });
        }

        if (info.MinDepartmentHours > 0 && !string.IsNullOrWhiteSpace(info.DepartmentTimeDepartment))
        {
            reqs.Add(new CharacterDepartmentTimeRequirement
            {
                Department = info.DepartmentTimeDepartment,
                Min = TimeSpan.FromHours(info.MinDepartmentHours),
            });
        }

        if (info.SpeciesIds.Count > 0)
        {
            reqs.Add(new CharacterSpeciesRequirement
            {
                Species = info.SpeciesIds.Distinct().Select(s => (ProtoId<Content.Shared.Humanoid.Prototypes.SpeciesPrototype>) s).ToList(),
            });
        }

        if (info.WhitelistedRequired)
            reqs.Add(new CharacterWhitelistRequirement());

        return reqs;
    }

    private static bool IsManaged(CharacterRequirement req)
    {
        switch (req)
        {
            // #Sirius Fix: inverted restrictions are not representable in the editor UI, so keep them.
            case CharacterJobRequirement jobReq:
                return !jobReq.Inverted;
            case CharacterDepartmentRequirement depReq:
                return !depReq.Inverted;
            case CharacterDepartmentTimeRequirement:
            case CharacterWhitelistRequirement:
                return true;
            case CharacterSpeciesRequirement speciesReq: // #Sirius Add
                return !speciesReq.Inverted;
            case CharacterLogicAndRequirement andReq:
                return andReq.Requirements.Any(IsManaged);
            case CharacterLogicOrRequirement orReq:
                return orReq.Requirements.Any(IsManaged);
            case CharacterLogicXorRequirement xorReq:
                return xorReq.Requirements.Any(IsManaged);
            default:
                return false;
        }
    }

    // #Sirius Add: service-format delta for UserData autosave and import/export.
    // Not a normal prototype file: the importer reads these fields directly and merges them into runtime.
    public static string SerializeDelta(
        IEnumerable<LoadoutEditorEuiState.LoadoutEditorItemInfo> loadouts,
        IEnumerable<string> deleted,
        IEnumerable<string> categories)
    {
        var sb = new StringBuilder();
        sb.AppendLine("#Sirius Add: admin loadout editor delta. Import with the loadout editor.");
        sb.AppendLine("version: 1");

        AppendStringList(sb, "deleted", deleted);
        AppendStringList(sb, "categories", categories);

        var list = loadouts.ToList();
        if (list.Count == 0)
        {
            sb.AppendLine("loadouts: []");
            return sb.ToString();
        }

        sb.AppendLine("loadouts:");
        foreach (var info in list)
        {
            sb.AppendLine($"- id: \"{Esc(info.Id)}\"");
            sb.AppendLine($"  category: \"{Esc(info.Category)}\"");
            sb.AppendLine($"  displayName: \"{Esc(info.DisplayName ?? string.Empty)}\"");
            sb.AppendLine($"  cost: {Math.Clamp(info.Cost, 0, 1000)}");
            sb.AppendLine($"  order: {Math.Clamp(info.Order, -10000, 10000)}");
            sb.AppendLine($"  maxLimit: {Math.Clamp(info.MaxLimit, 1, 100)}");
            sb.AppendLine($"  exclusive: {(info.Exclusive ? "true" : "false")}");
            sb.AppendLine($"  minDepartmentHours: {Math.Max(0, info.MinDepartmentHours)}");
            sb.AppendLine($"  departmentTimeDepartment: \"{Esc(info.DepartmentTimeDepartment ?? string.Empty)}\"");
            sb.AppendLine($"  whitelistedRequired: {(info.WhitelistedRequired ? "true" : "false")}");
            sb.AppendLine($"  restrictToJob: {(info.RestrictToJob ? "true" : "false")}");
            sb.AppendLine($"  restrictToDepartment: {(info.RestrictToDepartment ? "true" : "false")}");
            AppendIndentedStringList(sb, "items", info.Items, "  ");
            AppendIndentedStringList(sb, "jobIds", info.JobIds, "  ");
            AppendIndentedStringList(sb, "departmentIds", info.DepartmentIds, "  ");
            AppendIndentedStringList(sb, "speciesIds", info.SpeciesIds, "  ");
        }

        return sb.ToString();
    }

    private static void AppendStringList(StringBuilder sb, string key, IEnumerable<string> values)
    {
        var list = values.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().ToList();
        if (list.Count == 0)
        {
            sb.AppendLine($"{key}: []");
            return;
        }

        sb.AppendLine($"{key}:");
        foreach (var value in list)
            sb.AppendLine($"- \"{Esc(value)}\"");
    }

    private static void AppendIndentedStringList(
        StringBuilder sb,
        string key,
        IEnumerable<string> values,
        string indent)
    {
        var list = values.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().ToList();
        if (list.Count == 0)
        {
            sb.AppendLine($"{indent}{key}: []");
            return;
        }

        sb.AppendLine($"{indent}{key}:");
        foreach (var value in list)
            sb.AppendLine($"{indent}  - \"{Esc(value)}\"");
    }

    public static bool TryParseDelta(
        string yaml,
        out List<LoadoutEditorEuiState.LoadoutEditorItemInfo> loadouts,
        out List<string> deleted,
        out List<string> categories)
    {
        loadouts = new List<LoadoutEditorEuiState.LoadoutEditorItemInfo>();
        deleted = new List<string>();
        categories = new List<string>();

        try
        {
            using var reader = new StringReader(yaml);
            var document = DataNodeParser.ParseYamlStream(reader).FirstOrDefault();
            if (document?.Root is not MappingDataNode root)
                return false;

            if (root.TryGetValue("version", out var versionNode) && versionNode is ValueDataNode version)
            {
                if (!int.TryParse(version.Value, out var versionNumber) || versionNumber != 1)
                    return false;
            }

            deleted = ReadStringList(root, "deleted");
            categories = ReadStringList(root, "categories");

            if (!root.TryGetValue("loadouts", out var loadoutsNode) || loadoutsNode is not SequenceDataNode sequence)
                return true;

            foreach (var entry in sequence)
            {
                if (entry is not MappingDataNode map)
                    continue;

                var info = new LoadoutEditorEuiState.LoadoutEditorItemInfo
                {
                    Id = ReadString(map, "id"),
                    Category = ReadString(map, "category"),
                    DisplayName = ReadString(map, "displayName"),
                    Cost = ReadInt(map, "cost"),
                    Order = ReadInt(map, "order"),
                    MaxLimit = ReadInt(map, "maxLimit", 1),
                    Exclusive = ReadBool(map, "exclusive"),
                    MinDepartmentHours = ReadInt(map, "minDepartmentHours"),
                    DepartmentTimeDepartment = ReadString(map, "departmentTimeDepartment"),
                    WhitelistedRequired = ReadBool(map, "whitelistedRequired"),
                    RestrictToJob = ReadBool(map, "restrictToJob"),
                    RestrictToDepartment = ReadBool(map, "restrictToDepartment"),
                    Items = ReadStringList(map, "items"),
                    JobIds = ReadStringList(map, "jobIds"),
                    DepartmentIds = ReadStringList(map, "departmentIds"),
                    SpeciesIds = ReadStringList(map, "speciesIds"),
                };

                if (!string.IsNullOrWhiteSpace(info.Id))
                    loadouts.Add(info);
            }

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string ReadString(MappingDataNode map, string key)
    {
        return map.TryGetValue(key, out var node) && node is ValueDataNode value ? value.Value : string.Empty;
    }

    private static int ReadInt(MappingDataNode map, string key, int fallback = 0)
    {
        return map.TryGetValue(key, out var node) && node is ValueDataNode value
               && int.TryParse(value.Value, out var result)
            ? result
            : fallback;
    }

    private static bool ReadBool(MappingDataNode map, string key)
    {
        return map.TryGetValue(key, out var node) && node is ValueDataNode value
               && bool.TryParse(value.Value, out var result)
               && result;
    }

    private static List<string> ReadStringList(MappingDataNode map, string key)
    {
        if (!map.TryGetValue(key, out var node) || node is not SequenceDataNode sequence)
            return new List<string>();

        var result = new List<string>();
        foreach (var entry in sequence)
        {
            if (entry is ValueDataNode value && !string.IsNullOrWhiteSpace(value.Value))
                result.Add(value.Value);
        }

        return result;
    }
}
