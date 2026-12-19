using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Shared._Sirius.Administration.LoadoutEditor;
using Content.Shared.Administration;
using Content.Shared.Clothing.Loadouts.Prototypes;
using Content.Shared.Customization.Systems;
using Content.Shared.Eui;
using Content.Shared.Roles;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using System.Linq;

namespace Content.Server._Sirius.Administration.UI;

// #Sirius Add: server-side EUI for editing loadout prototypes at runtime.
public sealed class LoadoutEditorEui : BaseEui
{
    [Dependency] private readonly IAdminManager _admin = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly ILogManager _log = default!;
    [Dependency] private readonly LoadoutEditorPersistence _persistence = default!;

    private ISawmill _sawmill = default!;
    private string _status = string.Empty;
    private int _revision;
    private string _lastChangedId = string.Empty;
    private bool _lastChangeDeleted;
    // #Sirius Add: first state/import restores the whole delta, not a single edit.
    private bool _fullResync = true;

    public LoadoutEditorEui()
    {
        IoCManager.InjectDependencies(this);
        _sawmill = _log.GetSawmill("loadout-editor");
    }

    public override void Opened()
    {
        base.Opened();
        _status = string.Empty;
        _lastChangedId = string.Empty;
        _lastChangeDeleted = false;
        _fullResync = true;
        StateDirty();
        _admin.OnPermsChanged += OnPermsChanged;
    }

    public override void Closed()
    {
        base.Closed();
        _admin.OnPermsChanged -= OnPermsChanged;
    }

    private void OnPermsChanged(Content.Server.Administration.AdminPermsChangedEventArgs args)
    {
        if (args.Player == Player && !_admin.HasAdminFlag(Player, AdminFlags.Admin))
            Close();
        else
            StateDirty();
    }

    public override EuiStateBase GetNewState()
    {
        var canEdit = _admin.HasAdminFlag(Player, AdminFlags.Admin);
        var jobs = new List<LoadoutEditorEuiState.LoadoutEditorJobInfo>();
        foreach (var job in _proto.EnumeratePrototypes<JobPrototype>().OrderBy(j => Loc.GetString(j.Name)))
        {
            jobs.Add(new LoadoutEditorEuiState.LoadoutEditorJobInfo
            {
                JobId = job.ID,
                Name = Loc.GetString(job.Name),
                Department = GetDepartmentId(job.ID),
                Whitelisted = job.Whitelisted,
            });
        }

        var categories = _proto.EnumeratePrototypes<LoadoutCategoryPrototype>()
            .Select(c => c.ID)
            .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var species = _proto.EnumeratePrototypes<Content.Shared.Humanoid.Prototypes.SpeciesPrototype>()
            .OrderBy(s => Loc.GetString(s.Name))
            .Select(s => new LoadoutEditorEuiState.LoadoutEditorSpeciesInfo
            {
                Id = s.ID,
                Name = Loc.GetString(s.Name),
            })
            .ToList();

        var items = new List<LoadoutEditorEuiState.LoadoutEditorItemInfo>();
        foreach (var loadout in _proto.EnumeratePrototypes<LoadoutPrototype>().OrderBy(l => l.ID))
        {
            var info = ToInfo(loadout);
            items.Add(info);
        }

        var state = new LoadoutEditorEuiState
        {
            Jobs = jobs,
            Categories = categories,
            Species = species,
            Items = items,
            CanEdit = canEdit,
            StatusMessage = _status,
            Revision = _revision,
            LastChangedId = _lastChangedId,
            LastChangeDeleted = _lastChangeDeleted,
            // #Sirius Add: reset after consuming so later states only sync the last edit.
            FullResync = _fullResync,
        };
        _fullResync = false;
        return state;
    }

    private static LoadoutEditorEuiState.LoadoutEditorItemInfo ToInfo(LoadoutPrototype loadout)
    {
        var info = new LoadoutEditorEuiState.LoadoutEditorItemInfo
        {
            Id = loadout.ID,
            Category = loadout.Category,
            DisplayName = loadout.DisplayName, // #Sirius Add
            Cost = loadout.Cost,
            Order = loadout.Order,
            MaxLimit = loadout.MaxLimit <= 0 ? 1 : loadout.MaxLimit,
            Exclusive = loadout.Exclusive,
            Items = loadout.Items.Select(i => (string) i).ToList(),
            GuideEntryId = loadout.GuideEntry,
        };

        ExtractRestrictions(loadout.Requirements, info);
        return info;
    }

    private string GetDepartmentId(string jobId)
    {
        foreach (var dep in _proto.EnumeratePrototypes<DepartmentPrototype>())
        {
            if (dep.Roles.Contains(jobId))
                return dep.ID;
        }
        return string.Empty;
    }

    private static void ExtractRestrictions(List<CharacterRequirement> requirements, LoadoutEditorEuiState.LoadoutEditorItemInfo info)
    {
        foreach (var req in requirements)
        {
            switch (req)
            {
                case CharacterJobRequirement jobReq when !jobReq.Inverted:
                    info.JobIds.AddRange(jobReq.Jobs.Select(j => j.ToString()));
                    break;
                case CharacterDepartmentRequirement depReq when !depReq.Inverted:
                    info.DepartmentIds.AddRange(depReq.Departments.Select(d => d.ToString()));
                    break;
                case CharacterDepartmentTimeRequirement timeReq:
                    info.MinDepartmentHours = (int) Math.Ceiling(timeReq.Min.TotalHours);
                    info.DepartmentTimeDepartment = timeReq.Department.ToString();
                    break;
                case CharacterSpeciesRequirement speciesReq when !speciesReq.Inverted: // #Sirius Add
                    info.SpeciesIds.AddRange(speciesReq.Species.Select(s => s.ToString()));
                    break;
                case CharacterWhitelistRequirement:
                    info.WhitelistedRequired = true;
                    break;
                case CharacterLogicAndRequirement andReq:
                    ExtractRestrictions(andReq.Requirements, info);
                    break;
            }
        }

        info.JobIds = info.JobIds.Distinct().ToList();
        info.DepartmentIds = info.DepartmentIds.Distinct().ToList();
        info.SpeciesIds = info.SpeciesIds.Distinct().ToList();
        info.RestrictToJob = info.JobIds.Count > 0; // #Sirius Add: UI convenience
        info.RestrictToDepartment = info.DepartmentIds.Count > 0; // #Sirius Add
    }

    public override async void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (!_admin.HasAdminFlag(Player, AdminFlags.Admin))
        {
            _sawmill.Warning($"Player {Player.Name} tried to use loadout editor without permission.");
            return;
        }

        switch (msg)
        {
            case LoadoutEditorEuiMsg.RequestState:
                StateDirty();
                break;
            case LoadoutEditorEuiMsg.Save save:
                HandleSave(save);
                StateDirty();
                break;
            case LoadoutEditorEuiMsg.Delete del:
                HandleDelete(del);
                StateDirty();
                break;
            // #Sirius Add: export/import the persistent delta as a service YAML file.
            case LoadoutEditorEuiMsg.RequestExport:
                SendMessage(new LoadoutEditorEuiMsg.ExportResult { Yaml = _persistence.ExportYaml() });
                break;
            case LoadoutEditorEuiMsg.Import import:
                HandleImport(import);
                StateDirty();
                break;
        }
    }

    private void HandleDelete(LoadoutEditorEuiMsg.Delete msg)
    {
        var id = (msg.Id ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(id) || !_proto.TryIndex<LoadoutPrototype>(id, out _))
        {
            Fail(Loc.GetString("misfits-loadout-editor-error-not-found", ("id", id)));
            return;
        }

        // #Sirius Change: runtime removal plus a persistent tombstone/deletion in UserData.
        if (!_persistence.DeleteLoadout(id))
        {
            Fail(Loc.GetString("misfits-loadout-editor-error-delete", ("id", id)));
            return;
        }

        _sawmill.Info($"{Player.Name} deleted loadout prototype {id}");
        _status = Loc.GetString("misfits-loadout-editor-deleted-server", ("id", id));
        _lastChangedId = id;
        _lastChangeDeleted = true;
        _revision++;
    }

    private void HandleImport(LoadoutEditorEuiMsg.Import msg)
    {
        if (!_persistence.ImportYaml(msg.Yaml ?? string.Empty))
        {
            Fail(Loc.GetString("misfits-loadout-editor-import-error"));
            return;
        }

        _sawmill.Info($"{Player.Name} imported a loadout editor delta");
        _status = Loc.GetString("misfits-loadout-editor-import-server");
        _lastChangedId = string.Empty;
        _lastChangeDeleted = false;
        // #Sirius Add: imported delta touches several loadouts; mirror all of them on the client.
        _fullResync = true;
        _revision++;
    }

    private void HandleSave(LoadoutEditorEuiMsg.Save msg)
    {
        var id = (msg.Id ?? string.Empty).Trim();
        var category = (msg.Category ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(category))
        {
            Fail(Loc.GetString("misfits-loadout-editor-error-id-category"));
            return;
        }

        var info = FromSave(msg, id, category);
        // #Sirius Change: persistence service applies the edit and writes the delta to UserData immediately.
        if (!_persistence.SaveLoadout(info))
        {
            Fail(Loc.GetString("misfits-loadout-editor-error-create", ("id", id)));
            return;
        }

        _sawmill.Info($"{Player.Name} saved loadout prototype {id} (items={info.Items.Count}, cost={info.Cost})");
        _status = Loc.GetString("misfits-loadout-editor-saved-server", ("id", id));
        _lastChangedId = id;
        _lastChangeDeleted = false;
        _revision++;
    }

    private static LoadoutEditorEuiState.LoadoutEditorItemInfo FromSave(
        LoadoutEditorEuiMsg.Save msg, string id, string category)
    {
        return new LoadoutEditorEuiState.LoadoutEditorItemInfo
        {
            Id = id,
            Category = category,
            DisplayName = (msg.DisplayName ?? string.Empty).Trim(), // #Sirius Add
            Cost = Math.Clamp(msg.Cost, 0, 1000),
            Order = Math.Clamp(msg.Order, -10000, 10000),
            MaxLimit = Math.Clamp(msg.MaxLimit, 1, 100),
            Exclusive = msg.Exclusive,
            Items = msg.Items
                .Where(i => !string.IsNullOrWhiteSpace(i))
                .Distinct()
                .ToList(),
            JobIds = msg.JobIds.Distinct().ToList(),
            DepartmentIds = msg.DepartmentIds.Distinct().ToList(),
            MinDepartmentHours = 0,
            DepartmentTimeDepartment = string.Empty,
            WhitelistedRequired = msg.WhitelistedRequired,
            SpeciesIds = msg.SpeciesIds.Distinct().ToList(), // #Sirius Add
            RestrictToJob = msg.RestrictToJob,
            RestrictToDepartment = msg.RestrictToDepartment,
        };
    }

    private void Fail(string message)
    {
        _status = message;
        _sawmill.Warning(message);
        _lastChangedId = string.Empty;
        _revision++;
    }
}
