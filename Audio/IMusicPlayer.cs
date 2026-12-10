namespace Coraline.Audio;

public interface IMusicPlayer : IDisposable
{
    string? CurrentTrack { get; }
    void SetTrack(string? trackName, float volume = 0.34f);
}
