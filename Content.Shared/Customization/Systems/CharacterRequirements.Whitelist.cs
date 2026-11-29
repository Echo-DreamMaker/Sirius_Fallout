using Content.Shared.CCVar;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using JetBrains.Annotations;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;
using Robust.Shared.Network;
using Content.Shared._NC.Sponsor; // Forge-Change

namespace Content.Shared.Customization.Systems;


/// <summary>
///     Requires the player to be whitelisted if whitelists are enabled
/// </summary>
[UsedImplicitly]
[Serializable, NetSerializable]
public sealed partial class CharacterWhitelistRequirement : CharacterRequirement
{
    public override bool IsValid(JobPrototype job,
        HumanoidCharacterProfile profile,
        Dictionary<string, TimeSpan> playTimes,
        bool whitelisted,
        IPrototype prototype,
        IEntityManager entityManager,
        IPrototypeManager prototypeManager,
        IConfigurationManager configManager,
        ISharedSponsorManager sponsorManager, // Forge-Change
        out string? reason,
        int depth = 0)
    {
        reason = null;
        // Sirius Change: ВЛ-роли закрыты по умолчанию; CVar может временно открыть их.
        // Расовый whitelist этим не затрагивается — требование проверяется только для джоб.
        if (configManager.IsCVarRegistered("sirius.role_whitelist_free") &&
            configManager.GetCVar(CCVars.SiriusRoleWhitelistFree))
            return true;

        if (!configManager.IsCVarRegistered("whitelist.enabled"))
            return whitelisted;

        reason = Loc.GetString("character-whitelist-requirement", ("inverted", Inverted));
        return !configManager.GetCVar(CCVars.WhitelistEnabled) || whitelisted;
    }
}
