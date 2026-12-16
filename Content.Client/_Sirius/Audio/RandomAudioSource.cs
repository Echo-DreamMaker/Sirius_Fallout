using System;
using System.Collections.Generic;
using System.Numerics;
using Robust.Shared.Audio.Effects;
using Robust.Shared.Audio.Sources;

namespace Content.Client._Sirius.Audio;

/// <summary>
/// #Sirius Add: plays one randomly chosen source on each restart.
/// Lets UI clicks use several sound variants without touching the engine.
/// </summary>
public sealed class RandomAudioSource : IAudioSource
{
    private readonly IReadOnlyList<IAudioSource> _sources;
    private bool _disposed;

    public RandomAudioSource(IReadOnlyList<IAudioSource> sources)
    {
        if (sources.Count == 0)
            throw new ArgumentException("At least one audio source is required.", nameof(sources));

        _sources = sources;
    }

    public void Pause()
    {
        foreach (var source in _sources)
            source.Pause();
    }

    public void StartPlaying()
    {
        foreach (var source in _sources)
            source.StartPlaying();
    }

    public void StopPlaying()
    {
        foreach (var source in _sources)
            source.StopPlaying();
    }

    public void Restart()
    {
        if (_disposed)
            return;

        _sources[Random.Shared.Next(_sources.Count)].Restart();
    }

    public bool Playing
    {
        get => _sources[0].Playing;
        set
        {
            foreach (var source in _sources)
                source.Playing = value;
        }
    }

    public bool Looping
    {
        get => _sources[0].Looping;
        set
        {
            foreach (var source in _sources)
                source.Looping = value;
        }
    }

    public bool Global
    {
        get => _sources[0].Global;
        set
        {
            foreach (var source in _sources)
                source.Global = value;
        }
    }

    public Vector2 Position
    {
        get => _sources[0].Position;
        set
        {
            foreach (var source in _sources)
                source.Position = value;
        }
    }

    public float Pitch
    {
        get => _sources[0].Pitch;
        set
        {
            foreach (var source in _sources)
                source.Pitch = value;
        }
    }

    public float Volume
    {
        get => _sources[0].Volume;
        set
        {
            foreach (var source in _sources)
                source.Volume = value;
        }
    }

    public float Gain
    {
        get => _sources[0].Gain;
        set
        {
            foreach (var source in _sources)
                source.Gain = value;
        }
    }

    public float MaxDistance
    {
        get => _sources[0].MaxDistance;
        set
        {
            foreach (var source in _sources)
                source.MaxDistance = value;
        }
    }

    public float RolloffFactor
    {
        get => _sources[0].RolloffFactor;
        set
        {
            foreach (var source in _sources)
                source.RolloffFactor = value;
        }
    }

    public float ReferenceDistance
    {
        get => _sources[0].ReferenceDistance;
        set
        {
            foreach (var source in _sources)
                source.ReferenceDistance = value;
        }
    }

    public float Occlusion
    {
        get => _sources[0].Occlusion;
        set
        {
            foreach (var source in _sources)
                source.Occlusion = value;
        }
    }

    public float PlaybackPosition
    {
        get => _sources[0].PlaybackPosition;
        set
        {
            foreach (var source in _sources)
                source.PlaybackPosition = value;
        }
    }

    public Vector2 Velocity
    {
        get => _sources[0].Velocity;
        set
        {
            foreach (var source in _sources)
                source.Velocity = value;
        }
    }

    public void SetAuxiliary(IAuxiliaryAudio? audio)
    {
        foreach (var source in _sources)
            source.SetAuxiliary(audio);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        foreach (var source in _sources)
            source.Dispose();
    }
}
