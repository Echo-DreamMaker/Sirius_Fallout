// #Sirius Add: disease state carried by every mob.
using Content.Shared.Alert;

namespace Content.Shared._Sirius.Disease.Components;

/// <summary>
/// #Sirius Add: active diseases, permanent immunities and the accumulators used by
/// environmental infection sources. Added to characters on MapInit only.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiriusDiseaseCarrierComponent : Component
{
    [DataField, AutoNetworkedField]
    public Dictionary<ProtoId<SiriusDiseasePrototype>, SiriusDiseaseInstance> Diseases = new();

    /// <summary>Diseases the character cannot catch again (recovery or vaccination).</summary>
    [DataField, AutoNetworkedField]
    public HashSet<ProtoId<SiriusDiseasePrototype>> Immunities = new();

    /// <summary>#Sirius Add: vaccinations still waiting for their five-minute observation window.</summary>
    [DataField, AutoNetworkedField]
    public Dictionary<string, SiriusVaccinationState> Vaccinations = new();

    /// <summary>One global source check every N seconds.</summary>
    [DataField, AutoNetworkedField]
    public float EnvironmentAccumulator;

    // #Sirius Fix: отдельный таймер источников ран. Общий accumulator с болезнями приводил к
    // тому, что одна система съедала проверку другой.
    [DataField]
    public float WoundEnvironmentAccumulator;

    /// <summary>Consecutive seconds spent wet, used by the common-cold source.</summary>
    [DataField, AutoNetworkedField]
    public float WetSeconds;

    /// <summary>Reagent abuse per disease, used by the cirrhosis source.</summary>
    [DataField, AutoNetworkedField]
    public Dictionary<ProtoId<SiriusDiseasePrototype>, float> ExposureSeconds = new();

    /// <summary>How long each body part has been damaged enough to fester.</summary>
    [DataField, AutoNetworkedField]
    public Dictionary<string, float> WoundSeconds = new();

    // #Sirius Add: wound infections are tracked per limb, unlike the other diseases.
    [DataField, AutoNetworkedField]
    public Dictionary<string, SiriusWoundInfectionState> WoundInfections = new();

    /// <summary>#Sirius Add: time without a significant damage change, per candidate limb.</summary>
    [DataField, AutoNetworkedField]
    public Dictionary<string, float> WoundStability = new();

    /// <summary>#Sirius Add: damage at the start of the current candidate-limb window.</summary>
    [DataField, AutoNetworkedField]
    public Dictionary<string, float> WoundBaselineDamage = new();

    /// <summary>#Sirius Add: damage healed by the last bandage or stimpack application.</summary>
    [DataField, AutoNetworkedField]
    public float MedicalTreatmentSeconds;

    // #Sirius Add: organ infections are tracked per organ, using the host part's damage.
    [DataField, AutoNetworkedField]
    public Dictionary<string, SiriusOrganInfectionState> OrganInfections = new();

    /// <summary>#Sirius Add: time without a significant damage change, per candidate organ.</summary>
    [DataField, AutoNetworkedField]
    public Dictionary<string, float> OrganStability = new();

    /// <summary>#Sirius Add: host-part damage at the start of the candidate organ's window.</summary>
    [DataField, AutoNetworkedField]
    public Dictionary<string, float> OrganBaselineDamage = new();

    /// <summary>#Sirius Add: host-part damage healed by the last treatment application.</summary>
    [DataField, AutoNetworkedField]
    public float OrganMedicalTreatmentSeconds;

    /// <summary>#Sirius Add: separate source-check timer so organ rolls do not disturb wound rolls.</summary>
    [DataField, AutoNetworkedField]
    public float OrganEnvironmentAccumulator;

    /// <summary>#Sirius Add: worst infection stage last reflected in mood/crawl effects.</summary>
    [DataField, AutoNetworkedField]
    public int LastInfectionMoodLevel;

    [DataField, AutoNetworkedField]
    public ProtoId<AlertPrototype> DiseaseAlert = "SiriusDisease";

    // #Sirius Add: food prototypes or tags consumed recently. The timer lets cure checks
    // see a meal even if the environmental source check ran first.
    [ViewVariables, AutoNetworkedField]
    public HashSet<string> RecentlyEatenFoods = new();

    [ViewVariables, AutoNetworkedField]
    public float FoodMemorySeconds;

    // #Sirius Add: recent topical treatment, used by ointment cures.
    [ViewVariables, AutoNetworkedField]
    public float OintmentMemorySeconds;

    // #Sirius Add: the strap/mattress the character is currently buckled to.
    [ViewVariables, AutoNetworkedField]
    public EntityUid? BuckledTo;
}
