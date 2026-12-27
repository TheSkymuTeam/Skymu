using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Yggdrasil.Audio
{
    public abstract class AudioCapture : IDisposable
    {
        public const int FrameSize = 960;

        private readonly List<short> _pending = new List<short>(FrameSize);
        private readonly object _pendingGate = new object();
        private bool _disposed;

        public event Action<short[]> DataAvailable;

        public int SampleRate { get; }
        public int Channels { get; }

        protected AudioCapture(int sampleRate, int channels)
        {
            SampleRate = sampleRate;
            Channels = channels;
        }

        protected void OnRawData(short[] samples, int count)
        {
            short[] frames;
            lock (_pendingGate)
            {
                if (_disposed) return;
                for (int i = 0; i < count; i++)
                {
                    _pending.Add(samples[i]);
                    if (_pending.Count < FrameSize) continue;

                    frames = new short[FrameSize];
                    _pending.CopyTo(0, frames, 0, FrameSize);
                    _pending.RemoveRange(0, FrameSize);
                    DataAvailable?.Invoke(frames);
                }
            }
        }

        public abstract void Start();
        public abstract void Stop();

        public virtual void Dispose()
        {
            lock (_pendingGate)
            {
                _disposed = true;
                _pending.Clear();
            }
            DataAvailable = null;
        }
    }

    public abstract class AudioPlayback : IDisposable
    {
        public const int MaxBufferedFrames = 48000 * 2;

        private readonly Queue<short> _buffer = new Queue<short>();
        private readonly object _bufferGate = new object();
        protected readonly int SampleRate;
        protected readonly int Channels;
        private bool _disposed;

        protected AudioPlayback(int sampleRate, int channels)
        {
            SampleRate = sampleRate;
            Channels = channels;
        }

        public virtual void Write(byte[] interleavedPcm)
        {
            WriteSamples(interleavedPcm);
        }

        public void Write(short[] samples)
        {
            byte[] bytes = new byte[samples.Length * sizeof(short)];
            Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
            Write(bytes);
        }

        protected void WriteSamples(byte[] interleavedPcm)
        {
            int sampleCount = interleavedPcm.Length / sizeof(short);
            short[] samples = new short[sampleCount];
            Buffer.BlockCopy(interleavedPcm, 0, samples, 0, interleavedPcm.Length);

            lock (_bufferGate)
            {
                if (_disposed) return;
                int maxSamples = MaxBufferedFrames * Channels;
                while (_buffer.Count + samples.Length > maxSamples && _buffer.Count > 0)
                {
                    int drop = Math.Min(samples.Length, _buffer.Count);
                    for (int i = 0; i < drop; i++) _buffer.Dequeue();
                }
                for (int i = 0; i < samples.Length; i++) _buffer.Enqueue(samples[i]);
                Monitor.PulseAll(_bufferGate);
            }
        }

        protected int Read(short[] destination, int frameCount, int timeoutMs)
        {
            int needed = frameCount * Channels;
            lock (_bufferGate)
            {
                if (_disposed) return 0;
                while (_buffer.Count == 0)
                {
                    if (!Monitor.Wait(_bufferGate, timeoutMs))
                        return 0;
                    if (_disposed) return 0;
                }

                int count = Math.Min(needed, _buffer.Count);
                for (int i = 0; i < count; i++) destination[i] = _buffer.Dequeue();
                return count / Channels;
            }
        }

        public abstract void Start();
        public abstract void Stop();

        public virtual void Dispose()
        {
            lock (_bufferGate)
            {
                _disposed = true;
                _buffer.Clear();
                Monitor.PulseAll(_bufferGate);
            }
        }
    }

    public static class AudioDevices
    {
        public static AudioCapture CreateCapture(int sampleRate = 48000, int channels = 1)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return new WindowsAudioCapture(sampleRate, channels);
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                return new AudioQueueCapture(sampleRate, channels);
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                return new AlsaAudioCapture(sampleRate, channels);
            throw new PlatformNotSupportedException();
        }

        public static AudioPlayback CreatePlayback(int sampleRate = 48000, int channels = 2)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return new WindowsAudioPlayback(sampleRate, channels);
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                return new AudioQueuePlayback(sampleRate, channels);
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                return new AlsaAudioPlayback(sampleRate, channels);
            throw new PlatformNotSupportedException();
        }
    }
}
