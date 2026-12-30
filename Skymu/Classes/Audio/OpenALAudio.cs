/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU GPL 2.0 or later.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-2.0
// SPDX-License-Identifier: GPL-2.0-or-later
/*==========================================================*/

using Silk.NET.OpenAL;
using System;
using System.Runtime.InteropServices;
using System.Threading;
using Yggdrasil.Audio;

namespace Skymu.Audio
{
    public sealed class OpenALAudioCapture : AudioCapture
    {
        private const int AlcCaptureSamples = 0x312;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private unsafe delegate Device* CaptureOpenDeviceDelegate(byte* deviceName, uint frequency, int format, int bufferSize);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private unsafe delegate bool CaptureCloseDeviceDelegate(Device* device);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private unsafe delegate void CaptureStartDelegate(Device* device);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private unsafe delegate void CaptureStopDelegate(Device* device);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private unsafe delegate void CaptureSamplesDelegate(Device* device, void* buffer, int samples);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private unsafe delegate void GetIntegervDelegate(Device* device, int param, int size, int* values);

        private readonly ALContext _alc;
        private unsafe Device* _device;
        private Thread _thread;
        private volatile bool _running;

        public OpenALAudioCapture(int sampleRate, int channels) : base(sampleRate, channels)
        {
            _alc = ALContext.GetApi();
        }

        public override void Start()
        {
            if (_thread != null) return;
            _running = true;
            _thread = new Thread(CaptureLoop) { IsBackground = true, Name = "OpenALAudioCapture" };
            _thread.Start();
        }

        private unsafe void CaptureLoop()
        {
            IntPtr pOpen = (IntPtr)_alc.GetProcAddress(null, "alcCaptureOpenDevice");
            IntPtr pClose = (IntPtr)_alc.GetProcAddress(null, "alcCaptureCloseDevice");
            IntPtr pStart = (IntPtr)_alc.GetProcAddress(null, "alcCaptureStart");
            IntPtr pStop = (IntPtr)_alc.GetProcAddress(null, "alcCaptureStop");
            IntPtr pSamples = (IntPtr)_alc.GetProcAddress(null, "alcCaptureSamples");
            IntPtr pGetInt = (IntPtr)_alc.GetProcAddress(null, "alcGetIntegerv");
            if (pOpen == IntPtr.Zero || pClose == IntPtr.Zero || pStart == IntPtr.Zero || pStop == IntPtr.Zero || pSamples == IntPtr.Zero || pGetInt == IntPtr.Zero)
            {
                _running = false;
                return;
            }

            var captureOpenDevice = Marshal.GetDelegateForFunctionPointer<CaptureOpenDeviceDelegate>(pOpen);
            var captureCloseDevice = Marshal.GetDelegateForFunctionPointer<CaptureCloseDeviceDelegate>(pClose);
            var captureStart = Marshal.GetDelegateForFunctionPointer<CaptureStartDelegate>(pStart);
            var captureStop = Marshal.GetDelegateForFunctionPointer<CaptureStopDelegate>(pStop);
            var captureSamples = Marshal.GetDelegateForFunctionPointer<CaptureSamplesDelegate>(pSamples);
            var getIntegerv = Marshal.GetDelegateForFunctionPointer<GetIntegervDelegate>(pGetInt);

            BufferFormat format = Channels == 1 ? BufferFormat.Mono16 : BufferFormat.Stereo16;
            _device = captureOpenDevice(null, (uint)SampleRate, (int)format, SampleRate);
            if (_device == null)
            {
                _running = false;
                return;
            }

            captureStart(_device);
            short[] buffer = new short[FrameSize * Channels];

            while (_running)
            {
                int available = 0;
                getIntegerv(_device, AlcCaptureSamples, 1, &available);
                if (available >= FrameSize)
                {
                    fixed (short* p = buffer)
                    {
                        captureSamples(_device, p, FrameSize);
                    }
                    OnRawData(buffer, buffer.Length);
                }
                else
                {
                    Thread.Sleep(5);
                }
            }

            captureStop(_device);
            captureCloseDevice(_device);
            _device = null;
        }

        public override void Stop()
        {
            _running = false;
            Thread thread = _thread;
            _thread = null;
            if (thread != null && thread != Thread.CurrentThread && thread.IsAlive)
                thread.Join(500);
        }

        public override void Dispose()
        {
            Stop();
            base.Dispose();
        }
    }

    public sealed class OpenALAudioPlayback : AudioPlayback
    {
        private readonly AL _al;
        private readonly ALContext _alc;
        private unsafe Device* _device;
        private unsafe Context* _context;
        private uint _source;
        private uint[] _buffers;
        private Thread _thread;
        private volatile bool _running;

        public OpenALAudioPlayback(int sampleRate, int channels) : base(sampleRate, channels)
        {
            _al = AL.GetApi();
            _alc = ALContext.GetApi();
        }

        public override void Start()
        {
            if (_thread != null) return;
            _running = true;
            _thread = new Thread(PlaybackLoop) { IsBackground = true, Name = "OpenALAudioPlayback" };
            _thread.Start();
        }

        private unsafe void PlaybackLoop()
        {
            _device = _alc.OpenDevice("");
            if (_device == null)
            {
                _running = false;
                return;
            }

            _context = _alc.CreateContext(_device, null);
            if (_context == null || !_alc.MakeContextCurrent(_context))
            {
                CleanupDevice();
                _running = false;
                return;
            }

            _source = _al.GenSource();
            _buffers = new uint[4];
            for (int i = 0; i < _buffers.Length; i++)
                _buffers[i] = _al.GenBuffer();

            BufferFormat format = Channels == 1 ? BufferFormat.Mono16 : BufferFormat.Stereo16;
            short[] silence = new short[960 * Channels];
            for (int i = 0; i < _buffers.Length; i++)
            {
                QueueBuffer(_buffers[i], silence, format);
            }

            _al.SourceQueueBuffers(_source, _buffers);
            _al.SourcePlay(_source);

            short[] pcm = new short[960 * Channels];
            while (_running)
            {
                _al.GetSourceProperty(_source, GetSourceInteger.BuffersProcessed, out int processed);
                while (processed > 0)
                {
                    uint buffer = 0;
                    _al.SourceUnqueueBuffers(_source, 1, &buffer);

                    int frames = Read(pcm, 960, 20);
                    if (frames < 960)
                        Array.Clear(pcm, frames * Channels, (960 - frames) * Channels);

                    QueueBuffer(buffer, pcm, format);
                    _al.SourceQueueBuffers(_source, 1, &buffer);
                    processed--;
                }

                _al.GetSourceProperty(_source, GetSourceInteger.SourceState, out int state);
                if (state != (int)SourceState.Playing)
                    _al.SourcePlay(_source);

                Thread.Sleep(5);
            }

            _al.SourceStop(_source);

            _al.GetSourceProperty(_source, GetSourceInteger.BuffersQueued, out int queued);
            while (queued-- > 0)
            {
                uint buffer = 0;
                _al.SourceUnqueueBuffers(_source, 1, &buffer);
            }

            if (_buffers != null)
            {
                foreach (uint buffer in _buffers)
                    _al.DeleteBuffer(buffer);
            }
            if (_source != 0)
                _al.DeleteSource(_source);

            CleanupDevice();
        }

        private unsafe void QueueBuffer(uint buffer, short[] pcm, BufferFormat format)
        {
            fixed (short* p = pcm)
            {
                _al.BufferData(buffer, format, p, pcm.Length * sizeof(short), SampleRate);
            }
        }

        private unsafe void CleanupDevice()
        {
            if (_alc != null)
            {
                _alc.MakeContextCurrent(null);
                if (_context != null)
                {
                    _alc.DestroyContext(_context);
                    _context = null;
                }
                if (_device != null)
                {
                    _alc.CloseDevice(_device);
                    _device = null;
                }
            }
        }

        public override void Stop()
        {
            _running = false;
            Thread thread = _thread;
            _thread = null;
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
