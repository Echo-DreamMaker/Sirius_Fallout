using Robust.Shared.Prototypes;
using Content.Shared.Clothing;
// Sirius-Start
using Content.Shared.Inventory;
using Content.Shared.Access.Components;
using Content.Shared.PDA;
// Sirius-End

namespace Content.Shared.Chat.TypingIndicator;

public abstract class SharedTypingIndicatorSystem : EntitySystem
{
    public static readonly ProtoId<TypingIndicatorPrototype> InitialIndicatorId = "default";
    // Sirius-Start
    [Dependency] private readonly InventorySystem _inventorySystem = default!;
    // Sirius-End

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TypingIndicatorClothingComponent, ClothingGotEquippedEvent>(OnGotEquipped);
        SubscribeLocalEvent<TypingIndicatorClothingComponent, ClothingGotUnequippedEvent>(OnGotUnequipped);
    }

    private void OnGotEquipped(EntityUid uid, TypingIndicatorClothingComponent component, ClothingGotEquippedEvent args)
    {
        if (!TryComp<TypingIndicatorComponent>(args.Wearer, out var indicator))
            return;
        indicator.Prototype = component.Prototype;
    }

    private void OnGotUnequipped(EntityUid uid, TypingIndicatorClothingComponent component, ClothingGotUnequippedEvent args)
    {
        if (!TryComp<TypingIndicatorComponent>(args.Wearer, out var indicator))
            return;
        indicator.Prototype = InitialIndicatorId; // Sirius-Edit
    }

    // Sirius-Start
    protected ProtoId<TypingIndicatorPrototype>? GetIndicatorFromIdCard(EntityUid uid)
    {
        if (!TryGetIdCardFromSlot(uid, out var idUid))
            return null;

        if (!TryComp<AccessComponent>(idUid, out var access))
            return null;

        // NCR
        if (access.Tags.Contains("NCR")
            || access.Tags.Contains("NCRSGT")
            || access.Tags.Contains("NCRMedic")
            || access.Tags.Contains("NCRLT")
            || access.Tags.Contains("NCRRanger")
            || access.Tags.Contains("NCRProvost")
            || access.Tags.Contains("NCRCaptain")
            || access.Tags.Contains("NCRMajor"))
            return "NCR";

        // Brotherhood of Steel
        if (access.Tags.Contains("BOS")
            || access.Tags.Contains("BOSInitiate")
            || access.Tags.Contains("BOSKnight")
            || access.Tags.Contains("BOSScribe")
            || access.Tags.Contains("BOSPaladin")
            || access.Tags.Contains("BOSHeadPaladin"))
            return "BoS";

        // Caesar's Legion
        if (access.Tags.Contains("CaesarLegion")
            || access.Tags.Contains("CaesarLegionRecruit")
            || access.Tags.Contains("CaesarLegionSlave")
            || access.Tags.Contains("CaesarLegionFrumentarii")
            || access.Tags.Contains("CaesarLegionVexillarius")
            || access.Tags.Contains("CaesarLegionLegionnaireRecruit")
            || access.Tags.Contains("CaesarLegionLegionnaireWarrior")
            || access.Tags.Contains("CaesarLegionLegionnaireVeteran")
            || access.Tags.Contains("CaesarLegionDean")
            || access.Tags.Contains("CaesarLegionVeteranDecanus")
            || access.Tags.Contains("CaesarLegionOrator")
            || access.Tags.Contains("CaesarLegionCenturion")
            || access.Tags.Contains("CaesarLegionLegate"))
            return "Legion";

        // Vault
        if (access.Tags.Contains("VaultDweller")
            || access.Tags.Contains("VaultEngineer")
            || access.Tags.Contains("VaultMedical")
            || access.Tags.Contains("VaultSecurity")
            || access.Tags.Contains("VaultOverseer")
            || access.Tags.Contains("VaultCargo")
            || access.Tags.Contains("VaultCourier")
            || access.Tags.Contains("VaultSalvage"))
            return "vault";

        // Tribe
        if (access.Tags.Contains("TribeMember")
            || access.Tags.Contains("TribeChief"))
            return "tribe";

        // Town / Wasteland civilians
        if (access.Tags.Contains("TownieLaw")
            || access.Tags.Contains("TownieMayor")
            || access.Tags.Contains("TownieShopkeeper")
            || access.Tags.Contains("TownieDoctor")
            || access.Tags.Contains("TownieMechanic")
            || access.Tags.Contains("TownsPerson")
            || access.Tags.Contains("WastelandBartender")
            || access.Tags.Contains("WastelandReporter")
            || access.Tags.Contains("WastelandChaplain")
            || access.Tags.Contains("WastelandFarmer"))
            return "town";

        // 80s
        if (access.Tags.Contains("80s")
            || access.Tags.Contains("80sHead")
            || access.Tags.Contains("80sSlave"))
            return "80s";

        // Enclave
        if (access.Tags.Contains("Enclave")
            || access.Tags.Contains("EnclaveNCO")
            || access.Tags.Contains("EnclaveOfficer")
            || access.Tags.Contains("EnclaveCommand")
            || access.Tags.Contains("EnclaveScience")
            || access.Tags.Contains("EnclaveRoleAll")
            || access.Tags.Contains("EnclaveRoleScientist")
            || access.Tags.Contains("EnclaveRoleHeadScientist")
            || access.Tags.Contains("EnclaveRoleNCO")
            || access.Tags.Contains("EnclaveRoleJuniorOfficer")
            || access.Tags.Contains("EnclaveRoleSeniorOfficer")
            || access.Tags.Contains("EnclaveRoleCommander"))
            return "enclave";

        // Followers of the Apocalypse
        if (access.Tags.Contains("FollowersApocalypse")
            || access.Tags.Contains("FotA")
            || access.Tags.Contains("FotADoctor")
            || access.Tags.Contains("FotAHead"))
            return "FoA";

        return null;
    }
    private bool TryGetIdCardFromSlot(EntityUid uid, out EntityUid idUid)
    {
        idUid = default;

        if (!_inventorySystem.TryGetSlotEntity(uid, "id", out var slotEntity))
            return false;

        if (HasComp<AccessComponent>(slotEntity.Value))
        {
            idUid = slotEntity.Value;
            return true;
        }

        if (TryComp<PdaComponent>(slotEntity.Value, out var pda) && pda.ContainedId is { } containedId)
        {
            idUid = containedId;
            return true;
        }
        return false;
    }
    // Sirius-End
}
