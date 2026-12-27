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

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Yggdrasil.Audio;
using static ToxCore;

// TODO: Dynamic audio quality
// also omega please put the backend to use communication devices instead of normal n also dynamic audio device switch if that's not the case yet

// Taken from Discord.Network.CallUDP. Thanks to the devs! (patricktbp and omega, I think)
// message from omega: TODO move mic and speaker logic to app instead of plugin

namespace Tox
{
    class ToxCall
    {
        // Cancellation token used to stop the UDP receive loop cleanly on disconnect
        private CancellationTokenSource _cts;
        // A ring buffer that sits between the decoder and the audio device
        // Decoded PCM frames are written here and NAudio drains it at the hardware sample rate
        private AudioPlayback _playback;
        // The audio output device, plays back whatever is in the wave buffer
        // omega
        private bool _muted = false;

        // Tox stuff
        IntPtr av;
        UInt32 fid;

        // Properties for outgoing voice packets
        // (When we are talking, essentially)
        private AudioCapture _capture;

        // Update the send queue to store the required arguments for toxav_audio_send_frame
        private readonly Channel<(Int16[] pcm, UIntPtr sample_count, byte channels, UInt32 sampling_rate)> _sendQueue =
            Channel.CreateBounded<(Int16[] pcm, UIntPtr sample_count, byte channels, UInt32 sampling_rate)>(new BoundedChannelOptions(20)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = true
            });

        public ToxCall(IntPtr av, UInt32 fid)
        {
            this.av = av;
            this.fid = fid;
            InitAudio();
            InitMicrophone();
        }

        private void InitAudio()
        {
            _playback = AudioDevices.CreatePlayback(48000, 2);
            _playback.Start();
        }

        public void SetMuted(bool muted) { _muted = muted; }

        private void InitMicrophone()
        {
            try
            {
                _capture = AudioDevices.CreateCapture(48000, 1);
                _capture.DataAvailable += OnMicData;
                _capture.Start();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Tox: Failed to start recording: " + ex.Message);
                if (_capture != null)
                {
                    _capture.DataAvailable -= OnMicData;
                    _capture.Dispose();
                    _capture = null;
                }
            }
        }

        public void Start()
        {
            _cts = new CancellationTokenSource();
            _ = Task.Run(() => SendLoop(_cts.Token));
        }

        public void Stop()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            // Dispose of the microphone
            if (_capture != null)
            {
                _capture.DataAvailable -= OnMicData;
                _capture.Dispose();
                _capture = null;
            }
            // Dispose of the incoming audio
            if (_playback != null)
            {
                _playback.Dispose();
                _playback = null;
            }
        }

        private async Task SendLoop(CancellationToken cancellationToken)
        {
            var reader = _sendQueue.Reader;
            try
            {
                while (await reader.WaitToReadAsync(cancellationToken))
                {
                    while (reader.TryRead(out var packet))
                    {
                        if (_muted || !Core.avACall.SAudio) continue;
                        try
                        {
                            if (!toxav_audio_send_frame(av, fid, packet.pcm, packet.sample_count, packet.channels, packet.sampling_rate, out var err))
                            {
                                Debug.WriteLine($"Tox: Error when sending audio, {err}");
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"Tox: Error when sending audio, {ex.Message}");
                        }
                    }
                }
            }
            catch (OperationCanceledException) { }
        }

        public void HandleVoicePacket(Int16[] pcm, UIntPtr sample_count, byte channels, UInt32 sampling_rate)
        {
            int byteCount = (int)sample_count * channels * sizeof(short);
            byte[] pcmBytes = new byte[byteCount];
            Buffer.BlockCopy(pcm, 0, pcmBytes, 0, byteCount);

            _playback?.Write(pcmBytes);
        }

        private void OnMicData(short[] pcm)
        {
            if (pcm.Length < 960) return;

            Int16[] frame = new Int16[960];
            Buffer.BlockCopy(pcm, 0, frame, 0, 960 * sizeof(short));

            _sendQueue.Writer.TryWrite((frame, (UIntPtr)960, 1, 48000));
        }
    }
}