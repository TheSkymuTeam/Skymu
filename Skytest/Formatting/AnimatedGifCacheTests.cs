using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Skymu.Formatting;
using Xunit;

namespace Skytest.Formatting
{
    public class AnimatedGifCacheTests
    {
        private const string Url = "https://media.tenor.com/abc123/cat.gif";

        private static readonly byte[] GifBytes =
        {
            (byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a',
            1, 0, 1, 0,
        };

        [Fact]
        public async Task GetAsync_CachesSuccessfulResponse()
        {
            var handler = new DelegateHandler(_ => Task.FromResult(GifResponse(GifBytes)));
            var cache = new AnimatedGifCache(new HttpClient(handler));

            byte[] first = await cache.GetAsync(Url);
            byte[] second = await cache.GetAsync(Url);

            Assert.Same(first, second);
            Assert.Equal(1, handler.Count);
        }

        [Fact]
        public async Task GetAsync_DeduplicatesConcurrentRequests()
        {
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var handler = new DelegateHandler(async _ =>
            {
                await gate.Task;
                return GifResponse(GifBytes);
            });
            var cache = new AnimatedGifCache(new HttpClient(handler));

            Task<byte[]> first = cache.GetAsync(Url);
            Task<byte[]> second = cache.GetAsync(Url);
            gate.SetResult(true);
            byte[][] results = await Task.WhenAll(first, second);

            Assert.Equal(1, handler.Count);
            Assert.Same(results[0], results[1]);
        }

        [Fact]
        public async Task GetAsync_RejectsNonGifResponse()
        {
            var handler = new DelegateHandler(_ => Task.FromResult(
                GifResponse(new byte[] { 1, 2, 3, 4 })
            ));
            var cache = new AnimatedGifCache(new HttpClient(handler));

            await Assert.ThrowsAsync<InvalidDataException>(() => cache.GetAsync(Url));
            Assert.Equal(1, handler.Count);
        }

        [Fact]
        public async Task GetAsync_RejectsOversizedResponse()
        {
            var handler = new DelegateHandler(_ => Task.FromResult(GifResponse(GifBytes)));
            var cache = new AnimatedGifCache(new HttpClient(handler), maxBytes: 5);

            await Assert.ThrowsAsync<InvalidDataException>(() => cache.GetAsync(Url));
            Assert.Equal(1, handler.Count);
        }

        [Fact]
        public void IsGif_RecognizesGifHeaders()
        {
            Assert.True(AnimatedGifCache.IsGif(GifBytes));
            Assert.False(AnimatedGifCache.IsGif(new byte[] { 1, 2, 3, 4, 5, 6 }));
        }

        private static HttpResponseMessage GifResponse(byte[] bytes)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(bytes),
            };
        }

        private sealed class DelegateHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _send;

            public DelegateHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send)
            {
                _send = send;
            }

            public int Count { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken
            )
            {
                Count++;
                return await _send(request);
            }
        }
    }
}
