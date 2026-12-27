using Content.Shared.Chat.TypingIndicator;
using Robust.Client.GameObjects;
using Robust.Shared.Prototypes;
// Sirius-Start
using Robust.Shared.Random;
using static Robust.Client.Graphics.RSI;
// Sirius-End

namespace Content.Client.Chat.TypingIndicator;

public sealed partial class TypingIndicatorVisualizerSystem : VisualizerSystem<TypingIndicatorComponent> // Sirius-Edit
{
    [Dependency] private readonly IPrototypeManager _prototypeManager = default!;
    // Sirius-Start
    [Dependency] private readonly SpriteSystem _spriteSystem = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    // Sirius-End

    protected override void OnAppearanceChange(EntityUid uid, TypingIndicatorComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        // Sirius-Start
        var protoId = component.OverridePrototype ?? component.Prototype;
        // Sirius-End
        if (!_prototypeManager.TryIndex<TypingIndicatorPrototype>(protoId, out var proto)) // Sirius-Edit
        {
            Log.Error($"Unknown typing indicator id: {protoId}"); // Sirius-Edit
            return;
        }

        AppearanceSystem.TryGetData<bool>(uid, TypingIndicatorVisuals.IsTyping, out var isTyping, args.Component);
        // Sirius-Start
        AppearanceSystem.TryGetData<bool>(uid, TypingIndicatorVisuals.IsIdle, out var isIdle, args.Component);
        // Sirius-End

        // Sirius-Edit-Start
        var sprite = (uid, args.Sprite);

        if (!_spriteSystem.LayerMapTryGet(sprite, TypingIndicatorLayers.Base, out var layerIndex, false))
            layerIndex = _spriteSystem.LayerMapReserve(sprite, TypingIndicatorLayers.Base);

        if (!_spriteSystem.TryGetLayer(sprite, layerIndex, out var layer, false))
            return;

        var hasIdleState = proto.IdleState != null || proto.IdleState2 != null;
        var visible = isTyping || (isIdle && hasIdleState);

        var state = proto.TypingState;

        if (isTyping)
        {
            state = proto.TypingState;
        }
        else if (isIdle && hasIdleState)
        {
            if (proto.IdleState != null && proto.IdleState2 != null)
                state = _random.Prob(0.5f) ? proto.IdleState : proto.IdleState2;
            else if (proto.IdleState != null)
                state = proto.IdleState;
            else if (proto.IdleState2 != null)
                state = proto.IdleState2;
        }
        _spriteSystem.LayerSetRsi(layer, proto.SpritePath, new StateId(state));
        args.Sprite.LayerSetShader(layerIndex, proto.Shader);
        _spriteSystem.LayerSetOffset(sprite, layerIndex, proto.Offset);
        _spriteSystem.LayerSetVisible(sprite, layerIndex, visible);
        // Sirius-Edit-End
    }
}
