using FlatRedBall2.Audio;
using Microsoft.Xna.Framework.Media;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Audio;

public class AudioManagerTests
{
    private class FakeMusicBackend : IMusicBackend
    {
        public float Volume { get; set; }
        public float Pitch { get; set; }
        public bool IsRepeating { get; set; }
        public MediaState State { get; set; } = MediaState.Stopped;
        public int PlayCallCount { get; private set; }
        public int PauseCallCount { get; private set; }
        public int ResumeCallCount { get; private set; }
        public int StopCallCount { get; private set; }

        public void Play() { PlayCallCount++; State = MediaState.Playing; }
        public void Pause() { PauseCallCount++; State = MediaState.Paused; }
        public void Resume() { ResumeCallCount++; State = MediaState.Playing; }
        public void Stop() { StopCallCount++; State = MediaState.Stopped; }
    }

    [Fact]
    public void MusicEnabled_SetToTrue_ResumesMusicThatWasAlreadyPlaying()
    {
        var audioManager = new AudioManager();
        var backend = new FakeMusicBackend();
        audioManager.SetMusicBackend(backend);

        audioManager.MusicEnabled = false;
        audioManager.MusicEnabled = true;

        backend.ResumeCallCount.ShouldBe(1);
        backend.PlayCallCount.ShouldBe(1);
    }

    [Fact]
    public void MusicEnabled_SetToTrue_StartsOnlyTheLastMusicSetWhileDisabled()
    {
        var audioManager = new AudioManager { MusicEnabled = false };
        var replaced = new FakeMusicBackend();
        var current = new FakeMusicBackend();
        audioManager.SetMusicBackend(replaced);
        audioManager.SetMusicBackend(current);

        audioManager.MusicEnabled = true;

        replaced.PlayCallCount.ShouldBe(0);
        current.PlayCallCount.ShouldBe(1);
        current.State.ShouldBe(MediaState.Playing);
    }

    [Fact]
    public void MusicPitch_BackendInjected_SetsValueOnBackend()
    {
        var audioManager = new AudioManager();
        var backend = new FakeMusicBackend();
        audioManager.SetMusicBackend(backend);

        audioManager.MusicPitch = 0.5f;

        backend.Pitch.ShouldBe(0.5f);
    }

    [Fact]
    public void MusicVolume_BackendInjected_SetsValueOnBackend()
    {
        var audioManager = new AudioManager();
        var backend = new FakeMusicBackend();
        audioManager.SetMusicBackend(backend);

        audioManager.MusicVolume = 0.25f;

        backend.Volume.ShouldBe(0.25f);
    }

    [Fact]
    public void PauseSong_BackendInjected_CallsPauseOnBackend()
    {
        var audioManager = new AudioManager();
        var backend = new FakeMusicBackend();
        audioManager.SetMusicBackend(backend);

        audioManager.PauseSong();

        backend.PauseCallCount.ShouldBe(1);
    }

    // Play followed by Pause is not enough: a platform that loads the song in the background
    // ignores a Pause sent before loading finishes, then plays the song.
    [Fact]
    public void SetMusicBackend_MusicDisabled_NeverPlaysUntilEnabled()
    {
        var audioManager = new AudioManager { MusicEnabled = false };
        var backend = new FakeMusicBackend();

        audioManager.SetMusicBackend(backend);
        audioManager.MusicVolume = 0.25f;
        audioManager.PauseSong();
        audioManager.ResumeSong();

        backend.PlayCallCount.ShouldBe(0);
        backend.ResumeCallCount.ShouldBe(0);
    }
}
