using System;
using System.Collections.Generic;
using System.Linq;
using Content.Shared._Sirius.Administration.LoadoutEditor;
using Content.Shared.Clothing.Loadouts.Prototypes;
using Robust.Shared.ContentPack;
using Robust.Shared.IoC;
using Robust.Shared.Log;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Sirius.Administration;

// #Sirius Add: long-term storage for admin loadout editor changes.
// The delta lives in UserData so it survives restarts and deploys without touching repository YAML.
public sealed class LoadoutEditorPersistence
{
    [Dependency] private readonly IResourceManager _res = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly ILogManager _log = default!;

    private static readonly ResPath StorageDir = new("/loadout_editor");
    private static readonly ResPath StoragePath = new("/loadout_editor/loadouts.yml");

    private readonly Dictionary<string, LoadoutEditorEuiState.LoadoutEditorItemInfo> _loadouts =
        new(StringComparer.Ordinal);

    private readonly HashSet<string> _deleted = new(StringComparer.Ordinal);
    private readonly HashSet<string> _categories = new(StringComparer.Ordinal);
    private readonly HashSet<string> _originalLoadoutIds = new(StringComparer.Ordinal);
    private readonly HashSet<string> _originalCategoryIds = new(StringComparer.Ordinal);

    private ISawmill _sawmill = default!;
    private bool _initialized;

    public void Initialize()
    {
        if (_initialized)
            return;

        _initialized = true;
        _sawmill = _log.GetSawmill("loadout-editor");

        // Snapshot the prototypes shipped with the build. Only these can produce tombstones:
        // an editor-created prototype that is later deleted must simply disappear from the delta.
        foreach (var proto in _proto.EnumeratePrototypes<LoadoutPrototype>())
            _originalLoadoutIds.Add(proto.ID);
        foreach (var category in _proto.EnumeratePrototypes<LoadoutCategoryPrototype>())
            _originalCategoryIds.Add(category.ID);

        if (!_res.UserData.Exists(StoragePath))
            return;

        var yaml = _res.UserData.ReadAllText(StoragePath);
        if (!LoadoutEditorYaml.TryParseDelta(yaml, out var loadouts, out var deleted, out var categories))
        {
            _sawmill.Warning($"Failed to parse {StoragePath}; editor delta will start empty.");
            return;
        }

        foreach (var id in deleted)
        {
            _deleted.Add(id);
            RemovePrototype(id);
        }

        foreach (var category in categories)
            EnsureCategory(category);

        foreach (var info in loadouts)
        {
            _deleted.Remove(info.Id);
            ApplyLoadout(info);
            _loadouts[info.Id] = info;
        }

        _sawmill.Info($"Loaded loadout editor delta: {_loadouts.Count} overrides, {_deleted.Count} deletions.");
    }

    public string ExportYaml()
    {
        return LoadoutEditorYaml.SerializeDelta(
            _loadouts.Values.OrderBy(i => i.Id, StringComparer.Ordinal),
            _deleted.OrderBy(id => id, StringComparer.Ordinal),
            _categories.OrderBy(id => id, StringComparer.Ordinal));
    }

    public bool SaveLoadout(LoadoutEditorEuiState.LoadoutEditorItemInfo info)
    {
        if (string.IsNullOrWhiteSpace(info.Id) || string.IsNullOrWhiteSpace(info.Category))
            return false;

        if (!ApplyLoadout(info))
            return false;

        _loadouts[info.Id] = info;
        _deleted.Remove(info.Id);
        Persist();
        return true;
    }

    public bool DeleteLoadout(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !_proto.HasIndex<LoadoutPrototype>(id))
            return false;

        if (!RemovePrototype(id))
            return false;

        _loadouts.Remove(id);
        if (_originalLoadoutIds.Contains(id))
            _deleted.Add(id);

        Persist();
        return true;
    }

    public bool ImportYaml(string yaml)
    {
        if (!LoadoutEditorYaml.TryParseDelta(yaml, out var loadouts, out var deleted, out var categories))
            return false;

        // Imported tombstones are applied first so a re-created ID wins over its deletion.
        foreach (var id in deleted)
        {
            _deleted.Add(id);
            _loadouts.Remove(id);
            RemovePrototype(id);
        }

        foreach (var category in categories)
            EnsureCategory(category);

        foreach (var info in loadouts)
        {
            if (!ApplyLoadout(info))
                continue;

            _deleted.Remove(info.Id);
            _loadouts[info.Id] = info;
        }

        Persist();
        _sawmill.Info($"Imported loadout editor delta: {loadouts.Count} overrides, {deleted.Count} deletions.");
        return true;
    }

    private bool ApplyLoadout(LoadoutEditorEuiState.LoadoutEditorItemInfo info)
    {
        info.Items = info.Items
            .Where(i => !string.IsNullOrWhiteSpace(i) && _proto.HasIndex<EntityPrototype>(i))
            .Distinct()
            .ToList();
        info.JobIds = info.JobIds.Distinct().ToList();
        info.DepartmentIds = info.DepartmentIds.Distinct().ToList();
        info.SpeciesIds = info.SpeciesIds.Distinct().ToList();
        info.MaxLimit = Math.Clamp(info.MaxLimit, 1, 100);

        if (!EnsureCategory(info.Category))
            return false;

        try
        {
            if (_proto.TryIndex<LoadoutPrototype>(info.Id, out var existing))
            {
                LoadoutEditorYaml.ApplyInfo(_proto, existing, info);
                return true;
            }

            LoadoutEditorYaml.LoadRuntime(_proto, LoadoutEditorYaml.Loadout(info));
            return true;
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to apply loadout {info.Id}: {e}");
            return false;
        }
    }

    private bool EnsureCategory(string category)
    {
        if (string.IsNullOrWhiteSpace(category))
            return false;

        if (_proto.HasIndex<LoadoutCategoryPrototype>(category))
            return true;

        try
        {
            LoadoutEditorYaml.LoadRuntime(_proto, LoadoutEditorYaml.Category(category));
            // #Sirius Add: export only categories this editor actually created.
            if (!_originalCategoryIds.Contains(category))
                _categories.Add(category);
            return true;
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to create loadout category {category}: {e}");
            return false;
        }
    }

    private bool RemovePrototype(string id)
    {
        if (!_proto.HasIndex<LoadoutPrototype>(id))
            return true;

        try
        {
            LoadoutEditorYaml.RemoveRuntime(_proto, id);
            return true;
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to delete loadout {id}: {e}");
            return false;
        }
    }

    private void Persist()
    {
        try
        {
            _res.UserData.CreateDir(StorageDir);
            _res.UserData.WriteAllText(StoragePath, ExportYaml());
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to save loadout editor delta to {StoragePath}: {e}");
        }
    }
}
