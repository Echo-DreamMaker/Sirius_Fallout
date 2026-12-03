// #Sirius Add: disease eligibility rules for characters versus AI/NPC mobs.
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Shared._Sirius.Disease.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Robust.Shared.GameObjects;

namespace Content.Server._Sirius.Disease;

/// <summary>
/// #Sirius Add: only humanoid mobs without AI may become disease carriers.
///
/// #Sirius Add: this covers both roundstart/late-join characters and characters spawned by an
/// admin (species or job) or by "spawn here". Those spawned characters deliberately have no AI,
/// which is the distinguishing feature from animals, robots, wild mutants, plants, raiders and
/// every other mob spawned with an AI. The animal-carrier marker is excluded as well: such mobs
/// remain disease sources but never get sick themselves.
/// </summary>
public static class SiriusDiseaseCharacter
{
    public static bool IsEligible(EntityUid uid, IEntityManager entities)
    {
        if (!entities.EntityExists(uid))
            return false;

        if (!entities.HasComponent<MobStateComponent>(uid))
            return false;

        // #Sirius Add: HTN is the AI marker used by every targeted mob with an AI. The extra
        // combat/steering checks cover mobs that acquire AI parts without a full HTN prototype.
        if (entities.HasComponent<HTNComponent>(uid)
            || entities.HasComponent<NPCSteeringComponent>(uid)
            || entities.HasComponent<NPCMeleeCombatComponent>(uid)
            || entities.HasComponent<NPCRangedCombatComponent>(uid))
            return false;

        // #Sirius Add: source animals stay sources, never patients.
        if (entities.HasComponent<SiriusDiseaseAnimalCarrierComponent>(uid))
            return false;

        return entities.HasComponent<HumanoidAppearanceComponent>(uid);
    }
}
