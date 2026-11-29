// #Sirius Add: blood sampling, analysis, vaccinator and vaccine/vaccination use for Sirius diseases.
using System.Linq;
using Content.Server.Medical.Components;
using Content.Shared._Sirius.Disease;
using Content.Shared._Sirius.Disease.Components;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Sirius.Disease;

/// <summary>
/// #Sirius Add: a blood sample is drawn from an infected character, analyzed with a health
/// analyzer, then inserted into a vaccinator. The vaccinator produces five doses for that virus.
/// Vaccines grant immediate full immunity; vaccinations need a five-minute observation window.
/// </summary>
public sealed partial class SiriusVaccineSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly MetaDataSystem _meta = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SiriusDiseaseSystem _disease = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SiriusBloodSampleComponent, AfterInteractEvent>(OnSampleInteract);
        SubscribeLocalEvent<SiriusBloodSampleComponent, SiriusBloodSampleDoAfterEvent>(OnSampleDone);
        SubscribeLocalEvent<HealthAnalyzerComponent, InteractUsingEvent>(OnAnalyzerInteractUsing);
        SubscribeLocalEvent<SiriusBloodSampleComponent, SiriusBloodAnalysisDoAfterEvent>(OnAnalysisDone);
        SubscribeLocalEvent<SiriusVaccinatorComponent, InteractUsingEvent>(OnVaccinatorInteractUsing);
        SubscribeLocalEvent<SiriusVaccineComponent, AfterInteractEvent>(OnVaccineInteract);
        SubscribeLocalEvent<SiriusVaccineComponent, SiriusVaccineDoAfterEvent>(OnVaccineDone);
        SubscribeLocalEvent<SiriusVaccinationComponent, AfterInteractEvent>(OnVaccinationInteract);
        SubscribeLocalEvent<SiriusVaccinationComponent, SiriusVaccinationDoAfterEvent>(OnVaccinationDone);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<SiriusVaccinatorComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.Processing)
                continue;

            comp.Accumulator += frameTime;
            if (comp.Accumulator < comp.ProcessDelay)
                continue;

            comp.Processing = false;
            comp.Accumulator = 0f;

            if (comp.QueuedDisease is { } id)
                SpawnVaccines(uid, id, comp.DoseCount);

            comp.QueuedDisease = null;
        }
    }

    private void OnSampleInteract(EntityUid uid, SiriusBloodSampleComponent comp, AfterInteractEvent args)
    {
        if (args.Handled || args.Target == null || !args.CanReach)
            return;

        if (comp.Used || comp.Disease != null)
        {
            _popup.PopupEntity(Loc.GetString("sirius-disease-sample-used"), uid, args.User);
            args.Handled = true;
            return;
        }

        var target = args.Target.Value;
        var viruses = GetViruses(target);
        if (viruses.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("sirius-disease-sample-no-virus"), uid, args.User);
            args.Handled = true;
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, comp.DrawDelay,
            new SiriusBloodSampleDoAfterEvent(), uid, target: target, used: uid)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });

        _popup.PopupEntity(Loc.GetString("sirius-disease-sample-collecting"), uid, args.User);
        args.Handled = true;
    }

    private void OnSampleDone(EntityUid uid, SiriusBloodSampleComponent comp, SiriusBloodSampleDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target == null || comp.Used)
            return;

        var viruses = GetViruses(args.Target.Value);
        if (viruses.Count == 0)
            return;

        comp.Disease = _random.Pick(viruses).Id;
        comp.Used = true;
        Dirty(uid, comp);

        _popup.PopupEntity(Loc.GetString("sirius-disease-sample-collected"), uid, args.User);
        args.Handled = true;
    }

    private void OnAnalyzerInteractUsing(EntityUid uid, HealthAnalyzerComponent comp, InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<SiriusBloodSampleComponent>(args.Used, out var sample))
            return;

        if (!sample.Used || sample.Disease == null)
        {
            _popup.PopupEntity(Loc.GetString("sirius-disease-analysis-no-sample"), uid, args.User);
            args.Handled = true;
            return;
        }

        if (sample.Analyzed)
        {
            _popup.PopupEntity(Loc.GetString("sirius-disease-analysis-already"), uid, args.User);
            args.Handled = true;
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, sample.AnalysisDelay,
            new SiriusBloodAnalysisDoAfterEvent(), args.Used, target: uid, used: args.Used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });

        _popup.PopupEntity(Loc.GetString("sirius-disease-analysis-started"), uid, args.User);
        args.Handled = true;
    }

    private void OnAnalysisDone(EntityUid uid, SiriusBloodSampleComponent comp, SiriusBloodAnalysisDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        comp.Analyzed = true;
        Dirty(uid, comp);

        _popup.PopupEntity(Loc.GetString("sirius-disease-analysis-finished"), uid, args.User);
        args.Handled = true;
    }

    private void OnVaccinatorInteractUsing(EntityUid uid, SiriusVaccinatorComponent comp, InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!TryComp<SiriusBloodSampleComponent>(args.Used, out var sample)
            || !sample.Analyzed || sample.Disease == null)
        {
            _popup.PopupEntity(Loc.GetString("sirius-disease-vaccinator-no-sample"), uid, args.User);
            args.Handled = true;
            return;
        }

        if (comp.Processing)
        {
            _popup.PopupEntity(Loc.GetString("sirius-disease-vaccinator-busy"), uid, args.User);
            args.Handled = true;
            return;
        }

        comp.QueuedDisease = sample.Disease;
        comp.Processing = true;
        comp.Accumulator = 0f;
        QueueDel(args.Used);

        _popup.PopupEntity(Loc.GetString("sirius-disease-vaccinator-started"), uid, args.User);
        args.Handled = true;
    }

    private void SpawnVaccines(EntityUid vaccinator, string diseaseId, int doseCount)
    {
        if (!_proto.TryIndex<SiriusDiseasePrototype>(diseaseId, out var disease))
            return;

        for (var i = 0; i < doseCount; i++)
        {
            var vaccine = Spawn("SiriusVaccine", Transform(vaccinator).Coordinates);
            var comp = EnsureComp<SiriusVaccineComponent>(vaccine);
            comp.Disease = diseaseId;
            comp.Used = false;
            Dirty(vaccine, comp);

            _meta.SetEntityName(vaccine,
                Loc.GetString("sirius-disease-vaccine-named", ("disease", Loc.GetString(disease.Name))));
        }

        _popup.PopupEntity(Loc.GetString("sirius-disease-vaccinator-finished"), vaccinator);
    }

    private void OnVaccineInteract(EntityUid uid, SiriusVaccineComponent comp, AfterInteractEvent args)
    {
        if (args.Handled || args.Target == null || !args.CanReach)
            return;

        if (comp.Used || comp.Disease == null)
        {
            _popup.PopupEntity(Loc.GetString("sirius-disease-vaccine-empty"), uid, args.User);
            args.Handled = true;
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, comp.InjectDelay,
            new SiriusVaccineDoAfterEvent(), uid, target: args.Target, used: uid)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });

        args.Handled = true;
    }

    private void OnVaccineDone(EntityUid uid, SiriusVaccineComponent comp, SiriusVaccineDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target == null || comp.Disease == null)
            return;

        _disease.Vaccinate(args.Target.Value, comp.Disease);
        comp.Used = true;
        Dirty(uid, comp);

        _popup.PopupEntity(Loc.GetString("sirius-disease-vaccine-injected"), uid, args.User);
        args.Handled = true;
    }

    private void OnVaccinationInteract(EntityUid uid, SiriusVaccinationComponent comp, AfterInteractEvent args)
    {
        if (args.Handled || args.Target == null || !args.CanReach)
            return;

        if (comp.Used || comp.Disease == null || comp.StatusKey == null)
        {
            _popup.PopupEntity(Loc.GetString("sirius-disease-vaccination-empty"), uid, args.User);
            args.Handled = true;
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, comp.InjectDelay,
            new SiriusVaccinationDoAfterEvent(), uid, target: args.Target, used: uid)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });

        args.Handled = true;
    }

    private void OnVaccinationDone(EntityUid uid, SiriusVaccinationComponent comp, SiriusVaccinationDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target == null || comp.Disease == null || comp.StatusKey == null)
            return;

        if (!_disease.StartVaccination(args.Target.Value, comp.Disease, comp.StatusKey))
        {
            _popup.PopupEntity(Loc.GetString("sirius-disease-vaccination-refused"), uid, args.User);
            args.Handled = true;
            return;
        }

        comp.Used = true;
        Dirty(uid, comp);
        QueueDel(uid);

        _popup.PopupEntity(Loc.GetString("sirius-disease-vaccination-injected"), uid, args.User);
        args.Handled = true;
    }

    private List<ProtoId<SiriusDiseasePrototype>> GetViruses(EntityUid uid)
    {
        if (!TryComp<SiriusDiseaseCarrierComponent>(uid, out var carrier))
            return new List<ProtoId<SiriusDiseasePrototype>>();

        return carrier.Diseases.Keys
            .Where(id => _proto.TryIndex(id, out var proto)
                         && proto.Category == SiriusDiseaseCategory.Virus)
            .ToList();
    }
}
