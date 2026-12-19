using Content.Shared.Eui;
using Robust.Shared.Serialization;

namespace Content.Shared._Sirius.Administration.LoadoutEditor;

// #Sirius Add: shared EUI state/messages for admin loadout editor.
[Serializable, NetSerializable]
public sealed class LoadoutEditorEuiState : EuiStateBase
{
    public List<LoadoutEditorJobInfo> Jobs = new();
    public List<LoadoutEditorItemInfo> Items = new();
    public List<string> Categories = new(); // #Sirius Add: valid loadout category IDs
    public List<LoadoutEditorSpeciesInfo> Species = new(); // #Sirius Add
    public bool CanEdit;
    public string StatusMessage = string.Empty; // #Sirius Add: server-side result of the last save/delete
    public int Revision; // #Sirius Add: lets the client detect a fresh state
    public string LastChangedId = string.Empty; // #Sirius Add: only this prototype should be synced to clients
    public bool LastChangeDeleted; // #Sirius Add
    public bool FullResync; // #Sirius Add: startup restore/import changes many prototypes at once

    [Serializable, NetSerializable]
    public sealed class LoadoutEditorJobInfo
    {
        public string JobId = string.Empty;
        public string Name = string.Empty;
        public string Department = string.Empty;
        public bool Whitelisted;
    }

    [Serializable, NetSerializable]
    public sealed class LoadoutEditorSpeciesInfo
    {
        public string Id = string.Empty;
        public string Name = string.Empty;
    }

    [Serializable, NetSerializable]
    public sealed class LoadoutEditorItemInfo
    {
        public string Id = string.Empty;
        public string Category = string.Empty;
        public string DisplayName = string.Empty; // #Sirius Add
        public int Cost;
        public int Order; // #Sirius Add
        public int MaxLimit = 1; // #Sirius Add
        public bool Exclusive;
        public List<string> Items = new();
        public List<string> GuideEntry = new();
        public string GuideEntryId = string.Empty;
        public List<string> JobIds = new(); // empty = not job-restricted (visible to any role by requirements)
        public List<string> DepartmentIds = new();
        public int MinDepartmentHours;
        public string DepartmentTimeDepartment = string.Empty;
        public bool WhitelistedRequired;
        public bool RestrictToJob; // #Sirius Add
        public bool RestrictToDepartment; // #Sirius Add
        public List<string> SpeciesIds = new(); // #Sirius Add
    }
}

public static class LoadoutEditorEuiMsg
{
    [Serializable, NetSerializable]
    public sealed class Save : EuiMessageBase
    {
        public string Id = string.Empty;
        public string Category = string.Empty;
        public string DisplayName = string.Empty; // #Sirius Add
        public int Cost;
        public int Order; // #Sirius Add
        public int MaxLimit = 1; // #Sirius Add
        public bool Exclusive;
        public List<string> Items = new();
        public List<string> JobIds = new();
        public List<string> DepartmentIds = new();
        public int MinDepartmentHours;
        public string DepartmentTimeDepartment = string.Empty;
        public bool WhitelistedRequired;
        public bool RestrictToJob; // #Sirius Add
        public bool RestrictToDepartment; // #Sirius Add
        public List<string> SpeciesIds = new(); // #Sirius Add
    }

    [Serializable, NetSerializable]
    public sealed class Delete : EuiMessageBase
    {
        public string Id = string.Empty;
    }

    [Serializable, NetSerializable]
    public sealed class RequestState : EuiMessageBase
    {
    }

    // #Sirius Add: export the current editor delta as a service YAML file.
    [Serializable, NetSerializable]
    public sealed class RequestExport : EuiMessageBase
    {
    }

    [Serializable, NetSerializable]
    public sealed class ExportResult : EuiMessageBase
    {
        public string Yaml = string.Empty;
    }

    // #Sirius Add: replace/merge the editor delta from a client-selected YAML file.
    [Serializable, NetSerializable]
    public sealed class Import : EuiMessageBase
    {
        public string Yaml = string.Empty;
    }
}
