// #Sirius Add: regression test for sandbox mapping copy/paste buttons injected into entity spawn panel.
using Content.Client.Gameplay;
using Content.Shared.Input;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controllers.Implementations;
using Robust.Client.UserInterface.CustomControls;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SiriusMappingCopySandboxTests
{
    [Test]
    public async Task EntitySpawnWindowHasMappingSelectionCopyPasteButtons()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var ui = client.ResolveDependency<IUserInterfaceManager>();

        await client.WaitPost(() =>
        {
            var stateManager = client.ResolveDependency<Robust.Client.State.IStateManager>();
            if (stateManager.CurrentState is not GameplayState)
                stateManager.RequestStateChange<GameplayState>();

            ui.GetUIController<EntitySpawningUIController>().ToggleWindow();
        });

        await client.WaitRunTicks(10);

        await client.WaitAssertion(() =>
        {
            var window = FindEntitySpawnWindow(ui.WindowRoot);
            Assert.That(window, Is.Not.Null);

            var replaceRow = window!.ReplaceButton.Parent;
            Assert.That(replaceRow, Is.Not.Null);

            var replaceParent = replaceRow!.Parent;
            Assert.That(replaceParent, Is.Not.Null);

            var mappingRow = FindControlByName(window, "SiriusMappingCopyRow");
            Assert.That(mappingRow, Is.Not.Null);
            Assert.That(FindControlByName(mappingRow!, "SiriusSelectionButton"), Is.Not.Null);
            Assert.That(FindControlByName(mappingRow!, "SiriusCopyButton"), Is.Not.Null);
            Assert.That(FindControlByName(mappingRow!, "SiriusPasteButton"), Is.Not.Null);

            var multiPaste = FindControlByName(mappingRow!, "SiriusMultiPasteCheckBox") as CheckBox;
            Assert.That(multiPaste, Is.Not.Null);
            Assert.That(multiPaste!.Pressed, Is.False);
            Assert.That(FindControlByName(mappingRow!, "SiriusPasteButton")!.GetPositionInParent() + 1,
                Is.EqualTo(multiPaste.GetPositionInParent()));

            var snapToTiles = FindControlByName(mappingRow!, "SiriusSnapToTilesCheckBox") as CheckBox;
            Assert.That(snapToTiles, Is.Not.Null);
            Assert.That(snapToTiles!.Pressed, Is.True);

            // Inserted above Replace / Erase / Default, not inside the existing buttons row.
            Assert.That(mappingRow!.GetPositionInParent(), Is.LessThan(replaceRow.GetPositionInParent()));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AdminGhostContextContainsMappingHotkeys()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var input = client.ResolveDependency<IInputManager>();

        await client.WaitAssertion(() =>
        {
            var context = input.Contexts.GetContext("aghost");
            Assert.That(context.FunctionExistsHierarchy(ContentKeyFunctions.MappingSelection), Is.True);
            Assert.That(context.FunctionExistsHierarchy(ContentKeyFunctions.MappingCopy), Is.True);
            Assert.That(context.FunctionExistsHierarchy(ContentKeyFunctions.MappingPaste), Is.True);

            Assert.That(input.TryGetKeyBinding(ContentKeyFunctions.MappingSelection, out var selection), Is.True);
            Assert.That(selection.BaseKey, Is.EqualTo(Robust.Client.Input.Keyboard.Key.MouseLeft));
            Assert.That(selection.Mod1, Is.EqualTo(Robust.Client.Input.Keyboard.Key.Control));
        });

        await pair.CleanReturnAsync();
    }

    private static EntitySpawnWindow FindEntitySpawnWindow(Control root)
    {
        if (root is EntitySpawnWindow spawnWindow)
            return spawnWindow;

        foreach (var child in root.Children)
        {
            if (FindEntitySpawnWindow(child) is { } found)
                return found;
        }

        return null!;
    }

    private static Control FindControlByName(Control root, string name)
    {
        if (root.Name == name)
            return root;

        foreach (var child in root.Children)
        {
            if (FindControlByName(child, name) is { } found)
                return found;
        }

        return null!;
    }
}
