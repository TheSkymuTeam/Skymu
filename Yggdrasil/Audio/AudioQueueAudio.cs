using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Yggdrasil.Audio
{
    public sealed class AudioQueueCapture : AudioCapture
    {
        const string AudioToolbox = "/System/Library/Frameworks/AudioToolbox.framework/AudioToolbox";
        const uint kAudioFormatLinearPCM = 0x6C70636D;
        const uint kAudioFormatFlagIsSignedInteger = 4;
        const uint kAudioFormatFlagIsPacked = 8;

        [StructLayout(LayoutKind.Sequential)]
        struct AudioStreamBasicDescription
        {
            public double mSampleRate;
            public uint mFormatID;
            public uint mFormatFlags;
            public uint mBytesPerPacket;
            public uint mFramesPerPacket;
            public uint mBytesPerFrame;
            public uint mChannelsPerFrame;
            public uint mBitsPerChannel;
            public uint mReserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct AudioQueueBuffer
        {
            public uint mAudioDataBytesCapacity;
            public IntPtr mAudioData;
            public uint mAudioDataByteSize;
            public IntPtr mUserData;
            public uint mPacketDescriptionCapacity;
            public IntPtr mPacketDescriptions;
            public uint mPacketDescriptionCount;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void AudioQueueInputCallback(IntPtr userData, IntPtr queue, IntPtr buffer, IntPtr startTime, uint packetCount, IntPtr packetDescs);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueNewInput(
            ref AudioStreamBasicDescription format,
            AudioQueueInputCallback callback,
            IntPtr userData,
            IntPtr cfRunLoop,
            IntPtr cfRunLoopMode,
            uint flags,
            out IntPtr queue);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueAllocateBuffer(IntPtr queue, uint bufferSize, out IntPtr buffer);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueEnqueueBuffer(IntPtr queue, IntPtr buffer, uint packetCount, IntPtr packetDescs);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueStart(IntPtr queue, IntPtr startTime);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueStop(IntPtr queue, bool immediate);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueDispose(IntPtr queue, bool immediate);

        private readonly AudioQueueInputCallback _callback;
        private GCHandle _selfHandle;
        private IntPtr _queue = IntPtr.Zero;
        private IntPtr[] _buffers = new IntPtr[0];
        private bool _running;

        public AudioQueueCapture(int sampleRate, int channels) : base(sampleRate, channels)
        {
            _callback = OnInput;
        }

        public override void Start()
        {
            if (_running) return;

            var format = new AudioStreamBasicDescription
            {
                mSampleRate = SampleRate,
                mFormatID = kAudioFormatLinearPCM,
                mFormatFlags = kAudioFormatFlagIsSignedInteger | kAudioFormatFlagIsPacked,
                mBytesPerPacket = (uint)(sizeof(short) * Channels),
                mFramesPerPacket = 1,
                mBytesPerFrame = (uint)(sizeof(short) * Channels),
                mChannelsPerFrame = (uint)Channels,
                mBitsPerChannel = 16
            };

            _selfHandle = GCHandle.Alloc(this);
            int err = AudioQueueNewInput(ref format, _callback, GCHandle.ToIntPtr(_selfHandle),
                IntPtr.Zero, IntPtr.Zero, 0, out _queue);
            if (err != 0)
            {
                Trace.WriteLine($"[MIC] AudioQueueNewInput failed: {err}");
                _selfHandle.Free();
                return;
            }

            uint bufferSize = (uint)(FrameSize * sizeof(short) * Channels);
            _buffers = new IntPtr[3];
            for (int i = 0; i < _buffers.Length; i++)
            {
                err = AudioQueueAllocateBuffer(_queue, bufferSize, out _buffers[i]);
                if (err != 0) break;
                err = AudioQueueEnqueueBuffer(_queue, _buffers[i], 0, IntPtr.Zero);
                if (err != 0) break;
            }

            if (err != 0)
            {
                Trace.WriteLine($"[MIC] AudioQueue buffer setup failed: {err}");
                Stop();
                return;
            }

            err = AudioQueueStart(_queue, IntPtr.Zero);
            if (err != 0)
            {
                Trace.WriteLine($"[MIC] AudioQueueStart failed: {err}");
                Stop();
                return;
            }

            _running = true;
        }

        private void OnInput(IntPtr userData, IntPtr queue, IntPtr bufferPtr, IntPtr startTime, uint packetCount, IntPtr packetDescs)
        {
            if (!_running) return;
            var buffer = Marshal.PtrToStructure<AudioQueueBuffer>(bufferPtr);
            int count = (int)(buffer.mAudioDataByteSize / sizeof(short));
            short[] samples = new short[count];
            Marshal.Copy(buffer.mAudioData, samples, 0, count);
            OnRawData(samples, count);
            if (_running)
                AudioQueueEnqueueBuffer(queue, bufferPtr, 0, IntPtr.Zero);
        }

        public override void Stop()
        {
            _running = false;
            if (_queue != IntPtr.Zero)
            {
                AudioQueueStop(_queue, true);
                AudioQueueDispose(_queue, true);
                _queue = IntPtr.Zero;
            }
            _buffers = new IntPtr[0];
            if (_selfHandle.IsAllocated)
                _selfHandle.Free();
        }

        public override void Dispose()
        {
            Stop();
            base.Dispose();
        }
    }

    public sealed class AudioQueuePlayback : AudioPlayback
    {
        const string AudioToolbox = "/System/Library/Frameworks/AudioToolbox.framework/AudioToolbox";
        const uint kAudioFormatLinearPCM = 0x6C70636D;
        const uint kAudioFormatFlagIsSignedInteger = 4;
        const uint kAudioFormatFlagIsPacked = 8;
        const int FramesPerBuffer = 960;

        [StructLayout(LayoutKind.Sequential)]
        struct AudioStreamBasicDescription
        {
            public double mSampleRate;
            public uint mFormatID;
            public uint mFormatFlags;
            public uint mBytesPerPacket;
            public uint mFramesPerPacket;
            public uint mBytesPerFrame;
            public uint mChannelsPerFrame;
            public uint mBitsPerChannel;
            public uint mReserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct AudioQueueBuffer
        {
            public uint mAudioDataBytesCapacity;
            public IntPtr mAudioData;
            public uint mAudioDataByteSize;
            public IntPtr mUserData;
            public uint mPacketDescriptionCapacity;
            public IntPtr mPacketDescriptions;
            public uint mPacketDescriptionCount;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void AudioQueueOutputCallback(IntPtr userData, IntPtr queue, IntPtr buffer);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueNewOutput(
            ref AudioStreamBasicDescription format,
            AudioQueueOutputCallback callback,
            IntPtr userData,
            IntPtr cfRunLoop,
            IntPtr cfRunLoopMode,
            uint flags,
            out IntPtr queue);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueAllocateBuffer(IntPtr queue, uint bufferSize, out IntPtr buffer);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueEnqueueBuffer(IntPtr queue, IntPtr buffer, uint packetCount, IntPtr packetDescs);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueStart(IntPtr queue, IntPtr startTime);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueStop(IntPtr queue, bool immediate);

        [DllImport(AudioToolbox)]
        static extern int AudioQueueDispose(IntPtr queue, bool immediate);

        private readonly AudioQueueOutputCallback _callback;
        private GCHandle _selfHandle;
        private IntPtr _queue = IntPtr.Zero;
        private bool _running;

        public AudioQueuePlayback(int sampleRate, int channels) : base(sampleRate, channels)
        {
            _callback = OnOutput;
        }

        public override void Start()
        {
            if (_running) return;

            var format = new AudioStreamBasicDescription
            {
                mSampleRate = SampleRate,
                mFormatID = kAudioFormatLinearPCM,
                mFormatFlags = kAudioFormatFlagIsSignedInteger | kAudioFormatFlagIsPacked,
                mBytesPerPacket = (uint)(sizeof(short) * Channels),
                mFramesPerPacket = 1,
                mBytesPerFrame = (uint)(sizeof(short) * Channels),
                mChannelsPerFrame = (uint)Channels,
                mBitsPerChannel = 16
            };

            _selfHandle = GCHandle.Alloc(this);
            int err = AudioQueueNewOutput(ref format, _callback, GCHandle.ToIntPtr(_selfHandle),
                IntPtr.Zero, IntPtr.Zero, 0, out _queue);
            if (err != 0)
            {
                Trace.WriteLine($"[SPK] AudioQueueNewOutput failed: {err}");
                _selfHandle.Free();
                return;
            }

            uint bufferSize = (uint)(FramesPerBuffer * sizeof(short) * Channels);
            for (int i = 0; i < 3; i++)
            {
                err = AudioQueueAllocateBuffer(_queue, bufferSize, out IntPtr buffer);
                if (err != 0) break;
                var aqBuffer = Marshal.PtrToStructure<AudioQueueBuffer>(buffer);
                for (int j = 0; j < FramesPerBuffer * Channels; j++)
                    Marshal.WriteInt16(aqBuffer.mAudioData, j * sizeof(short), 0);
                aqBuffer.mAudioDataByteSize = bufferSize;
                Marshal.StructureToPtr(aqBuffer, buffer, false);
                err = AudioQueueEnqueueBuffer(_queue, buffer, 0, IntPtr.Zero);
                if (err != 0) break;
            }

            if (err != 0)
            {
                Trace.WriteLine($"[SPK] AudioQueue buffer setup failed: {err}");
                Stop();
                return;
            }

            err = AudioQueueStart(_queue, IntPtr.Zero);
            if (err != 0)
            {
                Trace.WriteLine($"[SPK] AudioQueueStart failed: {err}");
                Stop();
                return;
            }

            _running = true;
        }

        private void OnOutput(IntPtr userData, IntPtr queue, IntPtr bufferPtr)
        {
            if (!_running) return;
            var buffer = Marshal.PtrToStructure<AudioQueueBuffer>(bufferPtr);
            short[] samples = new short[FramesPerBuffer * Channels];
            int frames = Read(samples, FramesPerBuffer, 0);
            for (int i = frames * Channels; i < samples.Length; i++)
                samples[i] = 0;
            Marshal.Copy(samples, 0, buffer.mAudioData, samples.Length);
            buffer.mAudioDataByteSize = (uint)(samples.Length * sizeof(short));
            Marshal.StructureToPtr(buffer, bufferPtr, false);
            if (_running)
                AudioQueueEnqueueBuffer(queue, bufferPtr, 0, IntPtr.Zero);
        }

        public override void Stop()
        {
            _running = false;
            if (_queue != IntPtr.Zero)
            {
                AudioQueueStop(_queue, true);
                AudioQueueDispose(_queue, true);
                _queue = IntPtr.Zero;
            }
            if (_selfHandle.IsAllocated)
                _selfHandle.Free();
        }

        public override void Dispose()
        {
            Stop();
            base.Dispose();
        }
    }
}
