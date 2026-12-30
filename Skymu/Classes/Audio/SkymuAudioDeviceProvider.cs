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

using Yggdrasil.Audio;

namespace Skymu.Audio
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
