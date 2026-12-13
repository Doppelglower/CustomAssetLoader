using System.IO;

namespace CustomAssetLoader.Managers.SFX;

/// <summary>
/// One Unity AudioTrack clip converted to FMOD Core playback.
/// A struct so each ticker owns its trigger state when the list is copied.
/// </summary>
public struct SoundCue
{
    public float StartTime;
    public float ClipIn;
    public float Duration;
    public byte[] WavData;
    public bool Triggered;
    public ActivePlayback Playback;
}

/// <summary>
/// A Core sound this plugin created. Releasing it does not touch Studio events.
/// </summary>
public sealed class ActivePlayback
{
    public FMOD.Sound Sound;
    public FMOD.Channel Channel;
    public string TempPath;
    public bool HeardPlaying;

    public void SetPaused(bool paused)
    {
        if (Channel.hasHandle())
        {
            Channel.setPaused(paused);
        }
    }

    public bool IsPlaying()
    {
        if (!Channel.hasHandle())
        {
            return false;
        }

        FMOD.RESULT result = Channel.isPlaying(out bool playing);
        if (playing || result != FMOD.RESULT.OK)
        {
            HeardPlaying = true;
        }

        return playing;
    }

    public void Release()
    {
        if (Channel.hasHandle())
        {
            Channel.stop();
            Channel = default;
        }

        if (Sound.hasHandle())
        {
            Sound.release();
            Sound = default;
        }

        if (string.IsNullOrEmpty(TempPath))
        {
            return;
        }

        try
        {
            if (File.Exists(TempPath))
            {
                File.Delete(TempPath);
            }
        }
        catch
        {
            // The sample may still be opening the file. The next release retries.
        }

        if (!File.Exists(TempPath))
        {
            TempPath = null;
        }
    }
}

/// <summary>
/// Holds playbacks detached from a ticker (on motion switch, director stop, or destroy)
/// so audio tails finish naturally instead of being cut off, then releases FMOD resources
/// and temp files once playback ends.
/// </summary>
public static class OrphanPlaybacks
{
    private static readonly List<ActivePlayback> Active = new();

    public static void Add(ActivePlayback playback)
    {
        if (playback == null)
        {
            return;
        }

        if (!playback.IsPlaying() && playback.HeardPlaying)
        {
            playback.Release();
            return;
        }

        // Ensure a detached channel is not left paused forever.
        playback.SetPaused(false);
        Active.Add(playback);
    }

    public static void ReapFinished()
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            ActivePlayback playback = Active[i];
            if (playback == null)
            {
                Active.RemoveAt(i);
                continue;
            }

            if (!playback.IsPlaying() && playback.HeardPlaying)
            {
                playback.Release();
                Active.RemoveAt(i);
            }
        }
    }

    public static void ReleaseAll()
    {
        for (int i = 0; i < Active.Count; i++)
        {
            Active[i]?.Release();
        }

        Active.Clear();
    }
}
