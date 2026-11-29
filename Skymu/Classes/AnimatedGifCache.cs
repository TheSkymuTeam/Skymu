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
        private const int DefaultMaxBytes = 16 * 1024 * 1024;
        private const int DefaultMaxEntries = 24;

        private readonly HttpClient _client;
        private readonly int _maxBytes;
        private readonly int _maxEntries;
        private readonly object _gate = new object();
        private readonly Dictionary<string, byte[]> _bytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, Task<byte[]>> _pending = new Dictionary<string, Task<byte[]>>(StringComparer.Ordinal);
        private readonly LinkedList<string> _order = new LinkedList<string>();
        private readonly Dictionary<string, LinkedListNode<string>> _nodes = new Dictionary<string, LinkedListNode<string>>(StringComparer.Ordinal);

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

        public static AnimatedGifCache Default => _default ??= new AnimatedGifCache(Universal.SkymuHttpClient);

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
                    task = DownloadAsync(url, key);
                    _pending[key] = task;
                }
            }

            if (cancellationToken.CanBeCanceled)
            {
                Task completed = await Task.WhenAny(
                    task,
                    Task.Delay(Timeout.Infinite, cancellationToken)
                ).ConfigureAwait(false);
                if (completed != task)
                    cancellationToken.ThrowIfCancellationRequested();
            }

            return await task.ConfigureAwait(false);
        }

        private static string Normalize(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return url;
            return new UriBuilder(uri) { Fragment = string.Empty }.Uri.AbsoluteUri;
        }

        private async Task<byte[]> DownloadAsync(string url, string key)
        {
            try
            {
                using (var response = await _client.GetAsync(
                    url,
                    HttpCompletionOption.ResponseHeadersRead
                ).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();

                    long? length = response.Content.Headers.ContentLength;
                    if (length.HasValue && length.Value > _maxBytes)
                        throw new InvalidDataException("The GIF is too large.");

                    using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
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
                                    buffer.Length
                                ).ConfigureAwait(false);
                                if (read == 0)
                                    break;

                                total += read;
                                if (total > _maxBytes)
                                    throw new InvalidDataException("The GIF is too large.");

                                memory.Write(buffer, 0, read);
                            }

                            byte[] bytes = memory.ToArray();
                            if (!IsGif(bytes))
                                throw new InvalidDataException("The response is not a GIF.");

                            lock (_gate)
                                Store(key, bytes);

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
                    _pending.Remove(key);
            }
        }

        private void Store(string key, byte[] bytes)
        {
            if (_bytes.ContainsKey(key))
            {
                _bytes[key] = bytes;
                return;
            }

            _bytes[key] = bytes;
            LinkedListNode<string> node = _order.AddLast(key);
            _nodes[key] = node;

            while (_order.Count > _maxEntries)
            {
                string oldest = _order.First.Value;
                _order.RemoveFirst();
                _nodes.Remove(oldest);
                _bytes.Remove(oldest);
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
