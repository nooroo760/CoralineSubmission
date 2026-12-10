using NAudio.Wave;

namespace Coraline.Audio;

public sealed class LoopingMusicPlayer : IMusicPlayer
{
    private sealed class LoopWaveStream(WaveStream source) : WaveStream
    {
        public override WaveFormat WaveFormat => source.WaveFormat;
        public override long Length => source.Length;
        public override long Position { get => source.Position; set => source.Position = value; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var totalRead = 0;
            while (totalRead < count)
            {
                var read = source.Read(buffer, offset + totalRead, count - totalRead);
                if (read == 0)
                {
                    if (source.Position == 0) break;
                    source.Position = 0;
                }
                else totalRead += read;
            }
            return totalRead;
        }
    }

    private readonly string _audioDirectory;
    private readonly object _lock = new();
    private WaveOutEvent? _output;
    private AudioFileReader? _reader;
    private LoopWaveStream? _loopStream;
    private bool _disposed;

    public string? CurrentTrack { get; private set; }

    public LoopingMusicPlayer(string? audioDirectory = null)
    {
        _audioDirectory = audioDirectory ?? Path.Combine(AppContext.BaseDirectory, "Assets", "Audio");
    }

    public void SetTrack(string? trackName, float volume = 0.34f)
    {
        lock (_lock)
        {
            if (_disposed) return;
            var normalized = string.IsNullOrWhiteSpace(trackName) ? null : trackName.Trim();
            if (string.Equals(CurrentTrack, normalized, StringComparison.OrdinalIgnoreCase))
            {
                if (_output is not null) _output.Volume = Math.Clamp(volume, 0f, 1f);
                return;
            }

            StopCurrentLocked();
            CurrentTrack = normalized;
            if (normalized is null) return;

            var file = normalized.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? normalized : $"{normalized}.wav";
            var path = Path.Combine(_audioDirectory, file);
            if (!File.Exists(path)) return;

            try
            {
                _reader = new AudioFileReader(path);
                _loopStream = new LoopWaveStream(_reader);
                _output = new WaveOutEvent { Volume = Math.Clamp(volume, 0f, 1f) };
                _output.Init(_loopStream);
                _output.Play();
            }
            catch
            {
                StopCurrentLocked();
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            StopCurrentLocked();
        }
    }

    private void StopCurrentLocked()
    {
        try { _output?.Stop(); } catch { }
        try { _output?.Dispose(); } catch { }
        try { _loopStream?.Dispose(); } catch { }
        try { _reader?.Dispose(); } catch { }
        _output = null; _loopStream = null; _reader = null;
    }
}
