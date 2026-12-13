using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using System.Windows.Threading;

namespace GamerRadio.Services.Audio;

/// <summary>
/// One output device feeding a mixer. Each song is a <see cref="Track"/> added to the mixer,
/// so a new song can fade in while the old one fades out (crossfade) with no gap.
/// Track events are raised on the UI dispatcher.
/// </summary>
public sealed class AudioEngine : IDisposable
{
    public const int SampleRate = 44100;

    /// <summary>Short fades on manual changes avoid clicks without being noticeable.</summary>
    private const double ClickFreeFadeSeconds = 0.08;

    private readonly Dispatcher _dispatcher;
    private readonly MixingSampleProvider _mixer;
    private readonly VolumeSampleProvider _volume;
    private readonly WaveOutEvent _output;

    public AudioEngine(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, 2)) { ReadFully = true };
        _mixer.MixerInputEnded += (_, e) =>
        {
            if (e.SampleProvider is Track track)
            {
                _dispatcher.BeginInvoke(() =>
                {
                    TrackEnded?.Invoke(this, track);
                    // Still current after the handlers ran = nothing replaced it: nothing is playing.
                    if (Current == track)
                        Current = null;
                });
            }
        };

        _volume = new VolumeSampleProvider(_mixer);
        _output = new WaveOutEvent { DesiredLatency = 200 };
        _output.Init(_volume);
    }

    /// <summary>A track finished (reached its end or completed a fade-out).</summary>
    public event EventHandler<Track>? TrackEnded;

    /// <summary>A track is within its crossfade window of the end.</summary>
    public event EventHandler<Track>? TrackNearEnd;

    public Track? Current { get; private set; }

    public bool IsPaused => _output.PlaybackState != PlaybackState.Playing;

    public float Volume
    {
        get => _volume.Volume;
        set => _volume.Volume = Math.Clamp(value, 0f, 1f);
    }

    /// <summary>
    /// Starts a new track. The previous one fades out over <paramref name="crossfadeSeconds"/>
    /// (or a click-free instant if zero) while the new one fades in.
    /// </summary>
    /// <param name="nearEndSeconds">When to raise <see cref="TrackNearEnd"/>; 0 disables it.</param>
    public Track Play(byte[] mp3, object? tag, double crossfadeSeconds, double nearEndSeconds)
    {
        // Decode first: a bad file must not interrupt the song that's playing.
        var track = new Track(mp3, SampleRate, tag, nearEndSeconds,
            t => _dispatcher.BeginInvoke(() => TrackNearEnd?.Invoke(this, t)));

        double fade = crossfadeSeconds > 0 ? crossfadeSeconds : ClickFreeFadeSeconds;
        Current?.FadeOut(fade);
        track.FadeIn(Current is null ? ClickFreeFadeSeconds : fade);

        Current = track;
        _mixer.AddMixerInput(track);
        _output.Play();
        return track;
    }

    public void Pause() => _output.Pause();

    public void Resume() => _output.Play();

    /// <summary>Stops the current track (after a short fade) and pauses output.</summary>
    public void Stop()
    {
        Current?.FadeOut(ClickFreeFadeSeconds);
        Current = null;
    }

    public void Dispose()
    {
        _output.Stop();
        _output.Dispose();
    }
}
