// #Sirius Add: four disease categories with different spread targets.
namespace Content.Shared._Sirius.Disease;

/// <summary>
/// #Sirius Add: where a disease lives and how it can spread.
/// </summary>
public enum SiriusDiseaseCategory : byte
{
    /// <summary>Whole character. Mostly environmental, usually not contagious.</summary>
    Disease = 0,

    /// <summary>Whole character. Contagious within a small radius.</summary>
    Virus = 1,

    /// <summary>A single body part. May rarely move to another part.</summary>
    Infection = 2,

    /// <summary>A single organ. Never moves to another organ.</summary>
    OrganDisease = 3,
}
