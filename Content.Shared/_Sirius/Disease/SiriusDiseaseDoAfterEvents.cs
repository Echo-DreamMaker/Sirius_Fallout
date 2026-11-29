// #Sirius Add: DoAfter events for blood sampling, analysis, vaccines and vaccinations.
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Sirius.Disease;

[Serializable, NetSerializable]
public sealed partial class SiriusBloodSampleDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class SiriusBloodAnalysisDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class SiriusVaccineDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class SiriusVaccinationDoAfterEvent : SimpleDoAfterEvent;
