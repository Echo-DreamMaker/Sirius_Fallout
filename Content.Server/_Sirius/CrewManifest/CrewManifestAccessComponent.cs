namespace Content.Server._Sirius.CrewManifest;

/// <summary>
/// #Sirius Add: keeps the crew manifest program installed on this cartridge loader even when
/// <see cref="Content.Shared.CCVar.CCVars.CrewManifestUnsecure"/> is disabled.
/// Used by the admin PDA so admins always have the manifest without inserting a cartridge.
/// </summary>
[RegisterComponent]
public sealed partial class CrewManifestAccessComponent : Component
{
}
