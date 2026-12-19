using System;
using System.Collections.Generic;
using System.Linq;
using Content.Shared._Sirius.Administration.LoadoutEditor;
using Content.Shared.Clothing.Loadouts.Prototypes;
using Robust.Shared.Log;
using Robust.Shared.Prototypes;

namespace Content.Client._Sirius.Administration.UI.LoadoutEditor;

// #Sirius Add: mirrors server-side loadout edits into the client's prototype manager.
// The lobby loadout menu reads client prototypes, so server-only changes were invisible in the lobby.
public static class LoadoutEditorProtoSync
{
    // #Sirius Add: single-edit path used for normal Save/Delete.
    public static void Apply(IPrototypeManager proto, ISawmill sawmill, LoadoutEditorEuiState state)
    {
        if (string.IsNullOrWhiteSpace(state.LastChangedId))
            return;

        if (state.LastChangeDeleted || state.Items.All(i => i.Id != state.LastChangedId))
        {
            Remove(proto, sawmill, state.LastChangedId);
            return;
        }

        var info = state.Items.First(i => i.Id == state.LastChangedId);
        ApplyOne(proto, sawmill, info);
    }

    // #Sirius Add: full path used on first state (restored UserData delta) and after import.
    // The state is the complete server-side list, so anything missing there was deleted.
    public static void ApplyAll(IPrototypeManager proto, ISawmill sawmill, LoadoutEditorEuiState state)
    {
        var desired = new HashSet<string>(state.Items.Select(i => i.Id), StringComparer.Ordinal);

        foreach (var existing in proto.EnumeratePrototypes<LoadoutPrototype>().ToList())
        {
            if (!desired.Contains(existing.ID))
                Remove(proto, sawmill, existing.ID);
        }

        foreach (var info in state.Items)
            ApplyOne(proto, sawmill, info);

        sawmill.Info($"Mirrored complete loadout editor delta ({state.Items.Count} loadouts)");
    }

    private static void ApplyOne(
        IPrototypeManager proto,
        ISawmill sawmill,
        LoadoutEditorEuiState.LoadoutEditorItemInfo info)
    {
        try
        {
            if (!proto.HasIndex<LoadoutCategoryPrototype>(info.Category))
                LoadoutEditorYaml.LoadRuntime(proto, LoadoutEditorYaml.Category(info.Category));

            if (proto.TryIndex<LoadoutPrototype>(info.Id, out var existing))
            {
                // #Sirius Fix: mutate in place so unrelated requirement types (species, traits, invite,
                // inverted restrictions) are preserved on the client as well as on the server.
                LoadoutEditorYaml.ApplyInfo(proto, existing, info);
            }
            else
            {
                LoadoutEditorYaml.LoadRuntime(proto, LoadoutEditorYaml.Loadout(info));
            }

            sawmill.Info($"Applied client loadout override for {info.Id}");
        }
        catch (Exception e)
        {
            sawmill.Warning($"Failed to apply client loadout override for {info.Id}: {e}");
        }
    }

    private static void Remove(IPrototypeManager proto, ISawmill sawmill, string id)
    {
        if (!proto.HasIndex<LoadoutPrototype>(id))
            return;

        try
        {
            LoadoutEditorYaml.RemoveRuntime(proto, id);
            sawmill.Info($"Removed client loadout override for {id}");
        }
        catch (Exception e)
        {
            sawmill.Warning($"Failed to remove client loadout override for {id}: {e}");
        }
    }
}
