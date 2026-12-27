using NAudio.Wave;
using System;

namespace Yggdrasil.Audio
{
    public sealed class WindowsAudioCapture : AudioCapture
    {
        private WaveInEvent _waveIn;

        public WindowsAudioCapture(int sampleRate, int channels) : base(sampleRate, channels)
        {
        }

        public override void Start()
        {
            if (_waveIn != null) return;
            if (WaveInEvent.DeviceCount == 0) return;

            _waveIn = new WaveInEvent
            {
                WaveFormat = new WaveFormat(SampleRate, 16, Channels),
                BufferMilliseconds = 20,
                NumberOfBuffers = 4
            };
            _waveIn.DataAvailable += OnDataAvailable;
            try
            {
                _waveIn.StartRecording();
            }
            catch
            {
                _waveIn.DataAvailable -= OnDataAvailable;
                _waveIn.Dispose();
                _waveIn = null;
            }
        }

        private void OnDataAvailable(object sender, WaveInEventArgs e)
        {
            int count = Math.Min(e.BytesRecorded / sizeof(short), 960);
            short[] samples = new short[count];
            Buffer.BlockCopy(e.Buffer, 0, samples, 0, count * sizeof(short));
            OnRawData(samples, count);
        }

        public override void Stop()
        {
            if (_waveIn == null) return;
            _waveIn.DataAvailable -= OnDataAvailable;
            try { _waveIn.StopRecording(); } catch { }
            _waveIn.Dispose();
            _waveIn = null;
        }

        public override void Dispose()
        {
            Stop();
            base.Dispose();
        }
    }

    public sealed class WindowsAudioPlayback : AudioPlayback
    {
        private WaveOutEvent _waveOut;
        private BufferedWaveProvider _waveBuffer;

        public WindowsAudioPlayback(int sampleRate, int channels) : base(sampleRate, channels)
        {
        }

        public override void Start()
        {
            if (_waveOut != null) return;
            _waveBuffer = new BufferedWaveProvider(new WaveFormat(SampleRate, 16, Channels))
            {
                BufferDuration = TimeSpan.FromSeconds(2),
                DiscardOnBufferOverflow = true
            };
            _waveOut = new WaveOutEvent();
            _waveOut.Init(_waveBuffer);
            _waveOut.Play();
        }

        public override void Write(byte[] interleavedPcm)
        {
            _waveBuffer?.AddSamples(interleavedPcm, 0, interleavedPcm.Length);
        }

        public override void Stop()
        {
            if (_waveOut == null) return;
            try { _waveOut.Stop(); } catch { }
            _waveOut.Dispose();
            _waveOut = null;
            _waveBuffer = null;
        }

        public override void Dispose()
        {
            Stop();
            base.Dispose();
        }
    }
}
