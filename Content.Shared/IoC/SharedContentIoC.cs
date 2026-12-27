using Content.Shared.Humanoid.Markings;
using Content.Shared.Localizations;
using Content.Shared.Tag;
using Content.Shared.Whitelist;

namespace Content.Shared.IoC;

public static class SharedContentIoC
{
    public static void Register()
    {
        // #Sirius Fix: avoid duplicate-registration crashes, but don't use a static guard
        // (integration tests/YAML linter create fresh IoC containers in the same process).
        RegisterIfMissing<MarkingManager, MarkingManager>();
        RegisterIfMissing<ContentLocalizationManager, ContentLocalizationManager>();
        RegisterIfMissing<TagSystem>();
        RegisterIfMissing<EntityWhitelistSystem>();
    }

    private static void RegisterIfMissing<TInterface, TImplementation>()
        where TImplementation : class, TInterface
        where TInterface : class
    {
        try
        {
            IoCManager.Register<TInterface, TImplementation>();
        }
        catch (InvalidOperationException)
        {
            // Already registered in this container.
        }
    }

    private static void RegisterIfMissing<TImplementation>() where TImplementation : class
    {
        try
        {
            IoCManager.Register<TImplementation>();
        }
        catch (InvalidOperationException)
        {
            // Already registered in this container.
        }
    }
}
