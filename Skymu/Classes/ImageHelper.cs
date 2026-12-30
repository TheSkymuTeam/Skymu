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
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Skymu
{
    class ImageHelper
    {
        private const long MaxCacheBytes = 48L * 1024 * 1024;
        private const int AvatarDecodeWidth = 96;
        private const int MaxAvatarCacheEntries = 256;

        private sealed class CacheEntry
        {
            public Bitmap Bitmap;
            public long Bytes;
            public LinkedListNode<string> Node;
        }

        private static readonly object _cacheGate = new object();
        private static readonly Dictionary<string, CacheEntry> _cache = new Dictionary<
            string,
            CacheEntry
        >(StringComparer.Ordinal);
        private static readonly LinkedList<string> _cacheOrder = new LinkedList<string>();
        private static long _cacheBytes;

        private sealed class AvatarCacheEntry
        {
            public Bitmap Bitmap;
            public long Bytes;
            public LinkedListNode<int> Node;
        }

        private static readonly object _avatarCacheGate = new object();
        private static readonly Dictionary<int, AvatarCacheEntry> _avatarCache =
            new Dictionary<int, AvatarCacheEntry>();
        private static readonly LinkedList<int> _avatarCacheOrder = new LinkedList<int>();

        public static Bitmap Load(string path)
        {
            if (path.StartsWith("/"))
                path = path.Substring(1);
            return LoadFromPackUri($"avares://Skymu/Skins/{Universal.Skin}/Assets/{path}");
        }

        public static void Clear()
        {
            lock (_cacheGate)
            {
                _cache.Clear();
                _cacheOrder.Clear();
                _cacheBytes = 0;
            }
            lock (_avatarCacheGate)
            {
                _avatarCache.Clear();
                _avatarCacheOrder.Clear();
            }
        }

        public static Bitmap LoadFromPackUri(string uri)
        {
            lock (_cacheGate)
            {
                if (_cache.TryGetValue(uri, out var cached))
                {
                    try
                    {
                        _ = cached.Bitmap.PixelSize;
                        _cacheOrder.Remove(cached.Node);
                        _cacheOrder.AddLast(cached.Node);
                        return cached.Bitmap;
                    }
                    catch (NullReferenceException)
                    {
                        _cacheOrder.Remove(cached.Node);
                        _cache.Remove(uri);
                        _cacheBytes -= cached.Bytes;
                    }
                }
            }

            Bitmap img;
            using (var stream = AssetLoader.Open(new Uri(uri)))
                img = new Bitmap(stream);

            _ = img.PixelSize;
            long bytes = (long)img.PixelSize.Width * img.PixelSize.Height * 4;

            lock (_cacheGate)
            {
                var node = _cacheOrder.AddLast(uri);
                _cache[uri] = new CacheEntry
                {
                    Bitmap = img,
                    Bytes = bytes,
                    Node = node,
                };
                _cacheBytes += bytes;

                while (_cacheBytes > MaxCacheBytes && _cacheOrder.Count > 0)
                {
                    string oldest = _cacheOrder.First.Value;
                    _cacheOrder.RemoveFirst();
                    if (_cache.TryGetValue(oldest, out var removed))
                    {
                        _cacheBytes -= removed.Bytes;
                        _cache.Remove(oldest);
                    }
                }
            }

            return img;
        }

        public static Bitmap GenerateFromArray(byte[] data)
        {
            return GenerateFromArray(data, 0);
        }

        public static Bitmap GenerateFromArray(byte[] data, int decodeWidth)
        {
            if (data is null || data.Length == 0)
                return Universal.AnonymousAvatar;
            using (var stream = new MemoryStream(data))
            {
                if (decodeWidth > 0)
                    return Bitmap.DecodeToWidth(stream, decodeWidth);
                return new Bitmap(stream);
            }
        }

        public static Bitmap GenerateAvatarImageFromArray(byte[] data)
        {
            if (data is null || data.Length == 0)
                return Universal.AnonymousAvatar;

            int key = ComputeAvatarKey(data);
            lock (_avatarCacheGate)
            {
                if (_avatarCache.TryGetValue(key, out var cached))
                {
                    try
                    {
                        _ = cached.Bitmap.PixelSize;
                        _avatarCacheOrder.Remove(cached.Node);
                        _avatarCacheOrder.AddLast(cached.Node);
                        return cached.Bitmap;
                    }
                    catch (Exception)
                    {
                        _avatarCacheOrder.Remove(cached.Node);
                        _avatarCache.Remove(key);
                    }
                }
            }

            Bitmap img;
            try
            {
                img = GenerateFromArray(data, AvatarDecodeWidth);
            }
            catch
            {
                img = GenerateFromArray(data, 0);
            }
            if (img == null)
                return Universal.AnonymousAvatar;

            long bytes = (long)img.PixelSize.Width * img.PixelSize.Height * 4;
            lock (_avatarCacheGate)
            {
                if (_avatarCache.TryGetValue(key, out var existing))
                {
                    _avatarCacheOrder.Remove(existing.Node);
                    _avatarCacheOrder.AddLast(existing.Node);
                    return existing.Bitmap;
                }

                var node = _avatarCacheOrder.AddLast(key);
                _avatarCache[key] = new AvatarCacheEntry
                {
                    Bitmap = img,
                    Bytes = bytes,
                    Node = node,
                };
                while (_avatarCache.Count > MaxAvatarCacheEntries && _avatarCacheOrder.Count > 0)
                {
                    int oldest = _avatarCacheOrder.First.Value;
                    _avatarCacheOrder.RemoveFirst();
                    _avatarCache.Remove(oldest);
                }
            }

            return img;
        }

        private static int ComputeAvatarKey(byte[] data)
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + data.Length;
                int step = Math.Max(1, data.Length / 64);
                for (int i = 0; i < data.Length; i += step)
                    hash = hash * 31 + data[i];
                return hash;
            }
        }

        public static Bitmap Darken(Bitmap source)
        {
            if (source == null)
                return null;

            var wb = new WriteableBitmap(
                source.PixelSize,
                source.Dpi,
                source.Format,
                source.AlphaFormat
            );

            int stride = source.PixelSize.Width * 4;
            byte[] pixels = new byte[source.PixelSize.Height * stride];

            var handle = System.Runtime.InteropServices.GCHandle.Alloc(
                pixels,
                System.Runtime.InteropServices.GCHandleType.Pinned
            );

            try
            {
                source.CopyPixels(
                    new PixelRect(source.PixelSize),
                    handle.AddrOfPinnedObject(),
                    pixels.Length,
                    stride
                );
            }
            finally
            {
                handle.Free();
            }

            for (int i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = (byte)(255 - pixels[i]);
                pixels[i + 1] = (byte)(255 - pixels[i + 1]);
                pixels[i + 2] = (byte)(255 - pixels[i + 2]);
            }

            using (var fb = wb.Lock())
            {
                for (int y = 0; y < source.PixelSize.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(
                        pixels,
                        y * stride,
                        fb.Address + y * fb.RowBytes,
                        stride
                    );
                }
            }

            return wb;
        }

        public static string ResolveExtension(byte[] bytes, string existingName)
        {
            string ext = Path.GetExtension(existingName)?.ToLowerInvariant();
            if ( // does the file already have the extension? (unlikely)
                ext == ".png"
                || ext == ".jpg"
                || ext == ".jpeg"
                || ext == ".gif"
                || ext == ".webp"
            )
            {
                return existingName; // just save as is, the file has the extension already
            }

            if (bytes.Length >= 4) // are there magic bytes?
            {
                if ( // do they match up with any of the formats we know?
                    bytes[0] == 0x89
                    && bytes[1] == 0x50
                    && bytes[2] == 0x4E
                    && bytes[3] == 0x47
                )
                    return existingName + ".png"; // save as PNG
                if (bytes[0] == 0xFF && bytes[1] == 0xD8)
                    return existingName + ".jpg"; // save as JPEG
                if (bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46)
                    return existingName + ".gif"; // save as GIF
                if (bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46)
                    return existingName + ".webp"; // save as WebP
            }

            return existingName; // couldn't find proper extension, just save without an extension
        }
    }
}
