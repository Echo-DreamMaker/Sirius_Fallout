using System.Numerics;
using Content.Shared._Sirius.Preferences;
using Content.Shared.Preferences;
using Content.Shared.SSDIndicator;
using Content.Shared.StatusIcon;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Prototypes;

namespace Content.Client._Sirius.Lobby.UI;

/// <summary>
/// #Sirius Add - per-character UI customization window.
/// Категории: «Вид иконок SSD» и «Вид прогресс-бара».
/// </summary>
public sealed class CharacterUiCustomizationWindow : DefaultWindow
{
    private readonly Func<ProtoId<SsdIconPrototype>, HumanoidCharacterProfile> _onSsdChanged;
    private readonly Func<ProgressBarStyle, HumanoidCharacterProfile> _onProgressBarChanged;
    private readonly ProtoId<SsdIconPrototype> _currentSsd;
    private readonly ProgressBarStyle _currentProgressBar;

    public CharacterUiCustomizationWindow(
        HumanoidCharacterProfile profile,
        IPrototypeManager prototype,
        Func<ProtoId<SsdIconPrototype>, HumanoidCharacterProfile> onSsdChanged,
        Func<ProgressBarStyle, HumanoidCharacterProfile> onProgressBarChanged)
    {
        _onSsdChanged = onSsdChanged;
        _onProgressBarChanged = onProgressBarChanged;
        _currentSsd = profile.SsdIndicatorStyle;
        _currentProgressBar = profile.ProgressBarStyle;

        Title = Loc.GetString("character-ui-customization-title");
        MinSize = new Vector2(340, 220);

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(10, 30, 10, 10),
            SeparationOverride = 4,
        };
        AddChild(root);

        // --- SSD icon style ---
        root.AddChild(new Label
        {
            Text = Loc.GetString("character-ui-customization-ssd-header"),
            StyleClasses = { "LabelKeyText" },
        });

        var ssdOptions = new (string Id, string LocKey)[]
        {
            ("SSDIcon", "ui-options-ssd-indicator-default"),
            ("SSDIconZ", "ui-options-ssd-indicator-z"),
            ("SSDIconPower", "ui-options-ssd-indicator-power"),
            ("SSDIconCable", "ui-options-ssd-indicator-cable"),
            ("SSDIconReboot", "ui-options-ssd-indicator-reboot"),
        };

        var ssdButton = new OptionButton();
        for (var i = 0; i < ssdOptions.Length; i++)
        {
            ssdButton.AddItem(Loc.GetString(ssdOptions[i].LocKey), i);
            ssdButton.SetItemMetadata(i, ssdOptions[i].Id);
            if (ssdOptions[i].Id == _currentSsd.Id)
                ssdButton.SelectId(i);
        }

        ssdButton.OnItemSelected += args =>
        {
            ssdButton.SelectId(args.Id);
            if (ssdButton.GetItemMetadata(args.Id) is not string id)
                return;

            _onSsdChanged(id);
        };

        root.AddChild(ssdButton);

        // --- Progress bar style ---
        root.AddChild(new Label
        {
            Text = Loc.GetString("character-ui-customization-progressbar-header"),
            StyleClasses = { "LabelKeyText" },
            Margin = new Thickness(0, 6, 0, 0),
        });

        var pbOptions = new (ProgressBarStyle Style, string LocKey)[]
        {
            (ProgressBarStyle.Vanilla, "ui-options-progress-bar-vanilla"),
            (ProgressBarStyle.Modern, "ui-options-progress-bar-modern"),
            (ProgressBarStyle.Fallout, "ui-options-progress-bar-fallout"),
        };

        var pbButton = new OptionButton();
        for (var i = 0; i < pbOptions.Length; i++)
        {
            pbButton.AddItem(Loc.GetString(pbOptions[i].LocKey), i);
            pbButton.SetItemMetadata(i, pbOptions[i].Style);
            if (pbOptions[i].Style == _currentProgressBar)
                pbButton.SelectId(i);
        }

        pbButton.OnItemSelected += args =>
        {
            pbButton.SelectId(args.Id);
            if (pbButton.GetItemMetadata(args.Id) is not ProgressBarStyle style)
                return;

            _onProgressBarChanged(style);
        };

        root.AddChild(pbButton);
    }
}
