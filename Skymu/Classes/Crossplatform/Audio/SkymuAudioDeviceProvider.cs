using Yggdrasil.Audio;

namespace Skymu.Crossplatform.Audio
{
    public sealed class SkymuAudioDeviceProvider : IAudioDeviceProvider
    {
        public AudioCapture CreateCapture(int sampleRate = 48000, int channels = 1)
        {
            return new OpenALAudioCapture(sampleRate, channels);
        }

        public AudioPlayback CreatePlayback(int sampleRate = 48000, int channels = 2)
        {
            return new OpenALAudioPlayback(sampleRate, channels);
        }
    }
}
