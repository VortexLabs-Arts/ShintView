using ShintView.Core.Alerts;
using ShintView.Core.Services;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;

namespace ShintView.Windows.Desktop;

public sealed class SoundPlayer(Func<AlertSound, byte[]> load) : ISoundPlayer
{
    public void Play(AlertSound sound, double percent)
    {
        if (sound != AlertSound.None && percent > 0)
        {
            _ = Task.Run(() => PlayNow(SoundFile.AtVolume(load(sound), percent)));
        }
    }

    private static unsafe void PlayNow(byte[] wave)
    {
        fixed (byte* start = wave)
        {
            PInvoke.PlaySound(
                new PCWSTR((char*)start),
                HMODULE.Null,
                SND_FLAGS.SND_MEMORY | SND_FLAGS.SND_SYNC | SND_FLAGS.SND_NODEFAULT);
        }
    }
}
