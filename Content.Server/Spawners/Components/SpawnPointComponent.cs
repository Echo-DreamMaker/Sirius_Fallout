using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server.Spawners.Components;

[RegisterComponent]
public sealed partial class SpawnPointComponent : Component, ISpawnPoint
{
    [Dependency] private readonly IPrototypeManager _prototypeManager = default!;

    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("job_id")]
    private string? _jobId;

    /// <summary>
    /// The type of spawn point
    /// </summary>
    [DataField("spawn_type"), ViewVariables(VVAccess.ReadWrite)]
    public SpawnPointType SpawnType { get; set; } = SpawnPointType.Unset;

    /// <summary>
    ///     #Sirius Add - the raw job id. Unlike <see cref="Job"/> this never
    ///     throws when a map carries a stale or unknown job prototype.
    /// </summary>
    public string? JobId
    {
        get => string.IsNullOrEmpty(_jobId) ? null : _jobId;
        // #Sirius Add — tests and runtime callers can set a job id without touching the prototype manager.
        set => _jobId = value;
    }

    public JobPrototype? Job => JobId is { } jobId && _prototypeManager.TryIndex<JobPrototype>(jobId, out var job)
        ? job
        : null;

    public override string ToString()
    {
        return $"{_jobId} {SpawnType}";
    }
}

public enum SpawnPointType
{
    Unset = 0,
    LateJoin,
    Job,
    Observer,
}
