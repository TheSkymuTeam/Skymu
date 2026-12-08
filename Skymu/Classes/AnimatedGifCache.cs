/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU General Public License 3.0.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-3.0
// SPDX-License-Identifier: GPL-3.0-or-later
/*==========================================================*/

using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Skymu.Formatting
{
    public sealed class AnimatedGifCache
    {
        private const int MaxSingleEntryBytes = 16 * 1024 * 1024;
        private const int DefaultMaxBytes = 48 * 1024 * 1024;
        private const int DefaultMaxEntries = 24;

        private readonly HttpClient _client;
        private readonly int _maxBytes;
        private readonly int _maxEntries;
        private readonly object _gate = new object();
        private readonly Dictionary<string, byte[]> _bytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _sizes = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, Task<byte[]>> _pending = new Dictionary<string, Task<byte[]>>(StringComparer.Ordinal);
        private readonly Dictionary<string, CancellationTokenSource> _pendingSources = new Dictionary<string, CancellationTokenSource>(StringComparer.Ordinal);
        private readonly LinkedList<string> _order = new LinkedList<string>();
        private readonly Dictionary<string, LinkedListNode<string>> _nodes = new Dictionary<string, LinkedListNode<string>>(StringComparer.Ordinal);
        private long _totalBytes;
        private int _generation;

        private static AnimatedGifCache _default;

        public AnimatedGifCache(HttpClient client, int maxBytes = DefaultMaxBytes, int maxEntries = DefaultMaxEntries)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            if (maxBytes <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxBytes));
            if (maxEntries <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxEntries));

            _maxBytes = maxBytes;
            _maxEntries = maxEntries;
        }

        public static AnimatedGifCache Default
        {
            get
            {
                var cache = Volatile.Read(ref _default);
                if (cache != null)
                    return cache;
                var created = new AnimatedGifCache(Universal.SkymuHttpClient);
                return Interlocked.CompareExchange(ref _default, created, null) ?? created;
            }
        }

        public static void ClearDefault()
        {
            _default?.Clear();
        }

        public static bool IsGif(byte[] bytes)
        {
            return bytes != null
                && bytes.Length >= 6
                && bytes[0] == (byte)'G'
                && bytes[1] == (byte)'I'
                && bytes[2] == (byte)'F'
                && bytes[3] == (byte)'8'
                && (bytes[4] == (byte)'7' || bytes[4] == (byte)'9')
                && bytes[5] == (byte)'a';
        }

        public async Task<byte[]> GetAsync(string url, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(url))
                throw new ArgumentException("A GIF URL is required.", nameof(url));

            string key = Normalize(url);
            Task<byte[]> task;

            lock (_gate)
            {
                if (_bytes.TryGetValue(key, out var cached))
                {
                    Touch(key);
                    return cached;
                }

                if (!_pending.TryGetValue(key, out task))
                {
                    var source = new CancellationTokenSource();
                    _pendingSources[key] = source;
                    task = DownloadAsync(url, key, source, _generation);
                    _pending[key] = task;
                }
            }

            if (cancellationToken.CanBeCanceled)
            {
                var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                using (cancellationToken.Register(() => cancelled.TrySetResult(true)))
                {
                    Task completed = await Task.WhenAny(task, cancelled.Task).ConfigureAwait(false);
                    if (completed != task)
                        cancellationToken.ThrowIfCancellationRequested();
                }
            }

            return await task.ConfigureAwait(false);
        }

        private static string Normalize(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return url;
            return new UriBuilder(uri) { Fragment = string.Empty }.Uri.AbsoluteUri;
        }

        private async Task<byte[]> DownloadAsync(string url, string key, CancellationTokenSource source, int generation)
        {
            var downloadToken = source.Token;
            int maxEntryBytes = Math.Min(_maxBytes, MaxSingleEntryBytes);

            try
            {
                using (var response = await _client.GetAsync(
                    url,
                    HttpCompletionOption.ResponseHeadersRead,
                    downloadToken
                ).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();

                    long? length = response.Content.Headers.ContentLength;
                    if (length.HasValue && length.Value > maxEntryBytes)
                        throw new InvalidDataException("The GIF is too large.");

                    using (var stream = await response.Content.ReadAsStreamAsync(downloadToken).ConfigureAwait(false))
                    using (var memory = new MemoryStream())
                    {
                        byte[] buffer = ArrayPool<byte>.Shared.Rent(81920);
                        try
                        {
                            int total = 0;
                            while (true)
                            {
                                int read = await stream.ReadAsync(
                                    buffer,
                                    0,
                                    buffer.Length,
                                    downloadToken
                                ).ConfigureAwait(false);
                                if (read == 0)
                                    break;

                                total += read;
                                if (total > maxEntryBytes)
                                    throw new InvalidDataException("The GIF is too large.");

                                memory.Write(buffer, 0, read);
                            }

                            byte[] bytes = memory.ToArray();
                            if (!IsGif(bytes))
                                throw new InvalidDataException("The response is not a GIF.");

                            lock (_gate)
                            {
                                if (generation == _generation)
                                    Store(key, bytes);
                            }

                            return bytes;
                        }
                        finally
                        {
                            ArrayPool<byte>.Shared.Return(buffer);
                        }
                    }
                }
            }
            finally
            {
                lock (_gate)
                {
                    if (_pendingSources.TryGetValue(key, out var current) && ReferenceEquals(current, source))
                    {
                        _pending.Remove(key);
                        _pendingSources.Remove(key);
                    }
                }
            }
        }

        private void Store(string key, byte[] bytes)
        {
            if (_bytes.TryGetValue(key, out var previous))
            {
                _totalBytes -= previous.Length;
                _bytes[key] = bytes;
                _sizes[key] = bytes.Length;
                _totalBytes += bytes.Length;
                Touch(key);
            }
            else
            {
                _bytes[key] = bytes;
                _sizes[key] = bytes.Length;
                _totalBytes += bytes.Length;
                LinkedListNode<string> node = _order.AddLast(key);
                _nodes[key] = node;
            }

            while ((_order.Count > _maxEntries || _totalBytes > _maxBytes) && _order.Count > 0)
            {
                string oldest = _order.First.Value;
                _order.RemoveFirst();
                _nodes.Remove(oldest);
                if (_bytes.TryGetValue(oldest, out var removed))
                {
                    _totalBytes -= removed.Length;
                    _bytes.Remove(oldest);
                    _sizes.Remove(oldest);
                }
            }
        }

        public void Clear()
        {
            List<CancellationTokenSource> sources;
            lock (_gate)
            {
                _generation++;
                sources = new List<CancellationTokenSource>(_pendingSources.Values);
                _bytes.Clear();
                _sizes.Clear();
                _pending.Clear();
                _pendingSources.Clear();
                _order.Clear();
                _nodes.Clear();
                _totalBytes = 0;
            }
            foreach (var source in sources)
            {
                try { source.Cancel(); } catch { }
            }
        }

        private void Touch(string key)
        {
            if (!_nodes.TryGetValue(key, out var node))
                return;

            _order.Remove(node);
            _order.AddLast(node);
        }
    }
}
