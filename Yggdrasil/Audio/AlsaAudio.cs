using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Yggdrasil.Audio
{
    public sealed class AlsaAudioCapture : AudioCapture
    {
        const int SND_PCM_STREAM_CAPTURE = 0;
        const int SND_PCM_FORMAT_S16_LE = 2;
        const int SND_PCM_ACCESS_RW_INTERLEAVED = 3;
        const int EPIPE = 32;
        const uint LatencyUs = 20000;

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_open", CharSet = CharSet.Ansi)]
        static extern int snd_pcm_open(out IntPtr pcm, string name, int stream, int mode);

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_set_params")]
        static extern int snd_pcm_set_params(IntPtr pcm, int format, int access, uint channels, uint rate, int softResample, uint latency);

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_readi")]
        static extern int snd_pcm_readi(IntPtr pcm, [Out] short[] buffer, ulong size);

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_prepare")]
        static extern int snd_pcm_prepare(IntPtr pcm);

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_drop")]
        static extern int snd_pcm_drop(IntPtr pcm);

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_close")]
        static extern int snd_pcm_close(IntPtr pcm);

        private IntPtr _pcm = IntPtr.Zero;
        private Thread _thread;
        private volatile bool _running;

        public AlsaAudioCapture(int sampleRate, int channels) : base(sampleRate, channels)
        {
        }

        private static int OpenDevice(out IntPtr pcm, string[] devices, int stream, int format, int access, int channels, int rate)
        {
            foreach (string device in devices)
            {
                int err = snd_pcm_open(out pcm, device, stream, 0);
                if (err < 0) continue;
                err = snd_pcm_set_params(pcm, format, access, (uint)channels, (uint)rate, 1, LatencyUs);
                if (err >= 0) return 0;
                snd_pcm_close(pcm);
                pcm = IntPtr.Zero;
            }
            pcm = IntPtr.Zero;
            return -1;
        }

        public override void Start()
        {
            if (_thread != null) return;
            _running = true;
            _thread = new Thread(CaptureLoop) { IsBackground = true, Name = "AlsaAudioCapture" };
            _thread.Start();
        }

        private void CaptureLoop()
        {
            string[] devices = { "default", "sysdefault", "plughw:0,0" };
            short[] buffer = new short[FrameSize * Channels];

            while (_running)
            {
                int err = OpenDevice(out _pcm, devices, SND_PCM_STREAM_CAPTURE,
                    SND_PCM_FORMAT_S16_LE, SND_PCM_ACCESS_RW_INTERLEAVED, Channels, SampleRate);
                if (err < 0)
                {
                    Trace.WriteLine("[MIC] Could not open ALSA capture device.");
                    Thread.Sleep(250);
                    continue;
                }

                while (_running)
                {
                    int frames = snd_pcm_readi(_pcm, buffer, (ulong)FrameSize);
                    if (frames > 0)
                    {
                        OnRawData(buffer, frames * Channels);
                    }
                    else if (frames == -EPIPE)
                    {
                        snd_pcm_prepare(_pcm);
                    }
                    else if (frames < 0)
                    {
                        Trace.WriteLine($"[MIC] ALSA read error: {frames}");
                        break;
                    }
                }

                IntPtr pcm = _pcm;
                _pcm = IntPtr.Zero;
                if (pcm != IntPtr.Zero)
                {
                    snd_pcm_drop(pcm);
                    snd_pcm_close(pcm);
                }
            }
        }

        public override void Stop()
        {
            _running = false;
            Thread thread = _thread;
            _thread = null;
            IntPtr pcm = _pcm;
            _pcm = IntPtr.Zero;
            if (pcm != IntPtr.Zero)
            {
                snd_pcm_drop(pcm);
                snd_pcm_close(pcm);
            }
            if (thread != null && thread != Thread.CurrentThread && thread.IsAlive)
                thread.Join(500);
        }

        public override void Dispose()
        {
            Stop();
            base.Dispose();
        }
    }

    public sealed class AlsaAudioPlayback : AudioPlayback
    {
        const int SND_PCM_STREAM_PLAYBACK = 1;
        const int SND_PCM_FORMAT_S16_LE = 2;
        const int SND_PCM_ACCESS_RW_INTERLEAVED = 3;
        const int EPIPE = 32;
        const uint LatencyUs = 20000;

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_open", CharSet = CharSet.Ansi)]
        static extern int snd_pcm_open(out IntPtr pcm, string name, int stream, int mode);

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_set_params")]
        static extern int snd_pcm_set_params(IntPtr pcm, int format, int access, uint channels, uint rate, int softResample, uint latency);

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_writei")]
        static extern int snd_pcm_writei(IntPtr pcm, [In] short[] buffer, ulong size);

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_prepare")]
        static extern int snd_pcm_prepare(IntPtr pcm);

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_drop")]
        static extern int snd_pcm_drop(IntPtr pcm);

        [DllImport("libasound.so.2", EntryPoint = "snd_pcm_close")]
        static extern int snd_pcm_close(IntPtr pcm);

        private IntPtr _pcm = IntPtr.Zero;
        private Thread _thread;
        private volatile bool _running;

        public AlsaAudioPlayback(int sampleRate, int channels) : base(sampleRate, channels)
        {
        }

        public override void Start()
        {
            if (_thread != null) return;
            _running = true;
            _thread = new Thread(PlaybackLoop) { IsBackground = true, Name = "AlsaAudioPlayback" };
            _thread.Start();
        }

        private int OpenDevice(out IntPtr pcm, string[] devices)
        {
            foreach (string device in devices)
            {
                int err = snd_pcm_open(out pcm, device, SND_PCM_STREAM_PLAYBACK, 0);
                if (err < 0) continue;
                err = snd_pcm_set_params(pcm, SND_PCM_FORMAT_S16_LE,
                    SND_PCM_ACCESS_RW_INTERLEAVED, (uint)Channels, (uint)SampleRate, 1, LatencyUs);
                if (err >= 0) return 0;
                snd_pcm_close(pcm);
                pcm = IntPtr.Zero;
            }
            pcm = IntPtr.Zero;
            return -1;
        }

        private void PlaybackLoop()
        {
            string[] devices = { "default", "sysdefault", "plughw:0,0" };
            short[] buffer = new short[960 * Channels];

            while (_running)
            {
                if (OpenDevice(out _pcm, devices) < 0)
                {
                    Trace.WriteLine("[SPK] Could not open ALSA playback device.");
                    Thread.Sleep(250);
                    continue;
                }

                while (_running)
                {
                    int frames = Read(buffer, 960, 20);
                    if (frames < 960)
                        Array.Clear(buffer, frames * Channels, (960 - frames) * Channels);

                    int written = snd_pcm_writei(_pcm, buffer, 960);
                    if (written == -EPIPE)
                        snd_pcm_prepare(_pcm);
                    else if (written < 0)
                    {
                        Trace.WriteLine($"[SPK] ALSA write error: {written}");
                        break;
                    }
                }

                IntPtr pcm = _pcm;
                _pcm = IntPtr.Zero;
                if (pcm != IntPtr.Zero)
                {
                    snd_pcm_drop(pcm);
                    snd_pcm_close(pcm);
                }
            }
        }

        public override void Stop()
        {
            _running = false;
            Thread thread = _thread;
            _thread = null;
            IntPtr pcm = _pcm;
            _pcm = IntPtr.Zero;
            if (pcm != IntPtr.Zero)
            {
                snd_pcm_drop(pcm);
                snd_pcm_close(pcm);
            }
            if (thread != null && thread != Thread.CurrentThread && thread.IsAlive)
                thread.Join(500);
        }

        public override void Dispose()
        {
            Stop();
            base.Dispose();
        }
    }
}
