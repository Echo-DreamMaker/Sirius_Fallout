using Content.Shared.Humanoid.Markings;
using Content.Shared.Localizations;
using Content.Shared.Tag;
using Content.Shared.Whitelist;

namespace Content.Shared.IoC;

public static class SharedContentIoC
{
    private static bool _registered;

    public static void Register()
    {
        if (_registered)
            return;
        _registered = true;

        IoCManager.Register<MarkingManager, MarkingManager>();
        IoCManager.Register<ContentLocalizationManager, ContentLocalizationManager>();
        IoCManager.Register<TagSystem>();
        IoCManager.Register<EntityWhitelistSystem>();
    }
}
