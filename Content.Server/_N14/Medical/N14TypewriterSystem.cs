using Content.Server.Paper;
using Content.Server.Popups;
using Content.Shared._N14.Medical;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Interaction;
using Content.Shared.Paper;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Timing;
using static Content.Shared.Paper.SharedPaperComponent;

namespace Content.Server._N14.Medical;

/// <summary>
/// Sirius Add: typewriter holds paper and opens a writable paper UI as a proxy to the inserted paper.
/// </summary>
public sealed class N14TypewriterSystem : EntitySystem
{
    [Dependency] private readonly ItemSlotsSystem _slots = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;
    [Dependency] private readonly PaperSystem _paper = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<N14TypewriterComponent, BeforeActivatableUIOpenEvent>(OnBeforeUiOpen);
        SubscribeLocalEvent<N14TypewriterComponent, PaperInputTextMessage>(OnPaperInput);
    }

    private void OnBeforeUiOpen(EntityUid uid, N14TypewriterComponent component, BeforeActivatableUIOpenEvent args)
    {
        if (!TryGetPaper((uid, component), out var paper, out var paperComp))
        {
            _popup.PopupEntity(Loc.GetString("n14-typewriter-no-paper"), uid, args.User);
            // Sirius Add: close immediately when no paper is inserted.
            _ui.CloseUi(uid, PaperUiKey.Key);
            return;
        }

        paperComp.Mode = PaperAction.Write;
        Dirty(paper, paperComp);
        SyncUi(uid, paper, paperComp);

        // Delay 1 tick before refreshing UI state to ensure contents load on first open.
        Timer.Spawn(TimeSpan.Zero, () =>
        {
            if (Deleted(uid) || Deleted(paper) || !TryComp<PaperComponent>(paper, out var comp))
                return;
            if (!_ui.HasUi(uid, PaperUiKey.Key))
                return;
            comp.Mode = PaperAction.Write;
            Dirty(paper, comp);
            SyncUi(uid, paper, comp);
        });
    }

    private void OnPaperInput(EntityUid uid, N14TypewriterComponent component, PaperInputTextMessage args)
    {
        if (!TryGetPaper((uid, component), out var paper, out var paperComp))
            return;

        if (args.Text.Length > paperComp.ContentSize)
            return;

        // Sirius Add: save to the actual paper; keep typewriter UI in write mode.
        paperComp.PaperContent = args.Text;
        paperComp.Mode = PaperAction.Write;
        Dirty(paper, paperComp);

        if (TryComp<AppearanceComponent>(paper, out var appearance))
        {
            var status = string.IsNullOrWhiteSpace(args.Text) ? PaperStatus.Blank : PaperStatus.Written;
            _appearance.SetData(paper, PaperVisuals.Status, status, appearance);
        }

        // Typewriter sound on save.
        _audio.PlayPvs(new Robust.Shared.Audio.SoundPathSpecifier("/Audio/DeltaV/Weapons/Guns/Gunshots/typewriter.ogg"), uid);

        // Update paper metadata/UI for when paper is taken out.
        _paper.UpdateUserInterface(paper, paperComp);
        // Keep typewriter UI in write mode (avoid read-mode flicker).
        SyncUi(uid, paper, paperComp);
    }

    private bool TryGetPaper(Entity<N14TypewriterComponent> ent, out EntityUid paper, out PaperComponent paperComp)
    {
        paper = default;
        paperComp = default!;
        if (!_slots.TryGetSlot(ent, ent.Comp.SlotId, out var slot) || slot.Item is not { } item)
            return false;
        if (!TryComp<PaperComponent>(item, out var comp))
            return false;
        paper = item;
        paperComp = comp;
        return true;
    }

    private void SyncUi(EntityUid typewriter, EntityUid paper, PaperComponent paperComp)
    {
        _ui.SetUiState(typewriter, PaperUiKey.Key,
            new PaperBoundUserInterfaceState(paperComp.PaperContent, paperComp.StampedBy, paperComp.Mode));
    }
}
