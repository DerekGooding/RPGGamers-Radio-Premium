using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using System.IO;

namespace GamerRadio.Services.Audio;

/// <summary>
/// One decoded MP3 converted to the mixer's format, with fade in/out and a near-end signal.
/// Read is called on the audio thread; everything else on the UI thread, so state is locked.
/// </summary>
public sealed class Track : ISampleProvider
{
    private readonly object _lock = new();
    private readonly Mp3FileReader _reader;
    private readonly ISampleProvider _source;
    private readonly int _channels;
    private readonly double _nearEndSeconds;
    private readonly Action<Track> _onNearEnd;

    private float _gain = 1f;
    private float _gainStep;
    private float _gainTarget = 1f;
    private bool _fadingOut;
    private bool _finished;
    private bool _nearEndRaised;

    public Track(byte[] mp3, int sampleRate, object? tag, double nearEndSeconds, Action<Track> onNearEnd)
    {
        _reader = new Mp3FileReader(new MemoryStream(mp3));
        ISampleProvider source = _reader.ToSampleProvider();

        if (source.WaveFormat.Channels == 1)
            source = new MonoToStereoSampleProvider(source);
        else if (source.WaveFormat.Channels != 2)
            throw new NotSupportedException($"Unsupported channel count: {source.WaveFormat.Channels}");

        if (source.WaveFormat.SampleRate != sampleRate)
            source = new WdlResamplingSampleProvider(source, sampleRate);

        _source = source;
        _channels = source.WaveFormat.Channels;
        Tag = tag;
        Duration = _reader.TotalTime;
        _nearEndSeconds = nearEndSeconds;
        _onNearEnd = onNearEnd;
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    /// <summary>Whatever the caller wants to associate with this track (the song).</summary>
    public object? Tag { get; }

    public TimeSpan Duration { get; }

    public bool IsFadingOut
    {
        get { lock (_lock) return _fadingOut; }
    }

    public TimeSpan Position
    {
        get { lock (_lock) return _reader.CurrentTime; }
        set
        {
            lock (_lock)
            {
                TimeSpan clamped = value < TimeSpan.Zero ? TimeSpan.Zero : value > Duration ? Duration : value;
                _reader.CurrentTime = clamped;
                // Seeking back out of the crossfade window re-arms the near-end signal.
                if (Duration - clamped > TimeSpan.FromSeconds(_nearEndSeconds))
                    _nearEndRaised = false;
            }
        }
    }

    public void FadeIn(double seconds)
    {
        lock (_lock)
        {
            _gain = 0f;
            StartFade(1f, seconds);
        }
    }

    public void FadeOut(double seconds)
    {
        lock (_lock)
        {
            _fadingOut = true;
            _nearEndRaised = true; // a track on its way out never triggers the next song
            StartFade(0f, seconds);
        }
    }

    public int Read(float[] buffer, int offset, int count)
    {
        bool raiseNearEnd = false;
        int total;

        lock (_lock)
        {
            if (_finished)
                return 0;

            // Fill the whole request unless the file ends: the mixer drops inputs that return short.
            total = 0;
            while (total < count)
            {
                int read = _source.Read(buffer, offset + total, count - total);
                if (read == 0) break;
                total += read;
            }

            ApplyGain(buffer, offset, ref total);

            if (!_nearEndRaised && _nearEndSeconds > 0
                && Duration - _reader.CurrentTime <= TimeSpan.FromSeconds(_nearEndSeconds))
            {
                _nearEndRaised = true;
                raiseNearEnd = true;
            }
        }

        if (raiseNearEnd)
            _onNearEnd(this);

        return total;
    }

    private void StartFade(float target, double seconds)
    {
        _gainTarget = target;
        double samples = Math.Max(1, seconds * WaveFormat.SampleRate * _channels);
        _gainStep = (float)((target - _gain) / samples);
    }

    private void ApplyGain(float[] buffer, int offset, ref int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (_gainStep != 0f)
            {
                _gain += _gainStep;
                if ((_gainStep > 0 && _gain >= _gainTarget) || (_gainStep < 0 && _gain <= _gainTarget))
                {
                    _gain = _gainTarget;
                    _gainStep = 0f;
                }
            }

            buffer[offset + i] *= _gain;

            if (_fadingOut && _gain <= 0f)
            {
                // Fade-out done: silence the rest and finish so the mixer removes us.
                Array.Clear(buffer, offset + i, count - i);
                _finished = true;
                return;
            }
        }
    }
}
