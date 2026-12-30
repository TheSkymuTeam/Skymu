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

// Originally from Naticord which is found here: https://github.com/Naticord/naticord/blob/dev/Naticord/Networking/API.cs
// This is done with permission from the original creator (patricktbp). Later modified by OmegaAOL.

using Discord.Networking.Managers;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yggdrasil;
using Yggdrasil.Bottles;
using Yggdrasil.Models;
using System.Threading;
using System.Threading.Tasks;
using Yggdrasil.Bifrost.Http;

namespace Discord.Networking
{
    internal class DiscordClient
    {
        private readonly ConfigManager ConfigManager = new ConfigManager();

        // Reuse client (less memory usage)
        internal readonly HttpClient InternalHttpClient;

        // Configuration (Firefox 115 ESR on Windows 10)
        public string XSuperProperties = null;
        public const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:109.0) Gecko/20100101 Firefox/115.0";

        // Constants (Instead of hardcoding magic strings)
        public const string CaptchaCancelled = "[API/CaptchaCancelled]";
        public const string ParseError = "[API/ParseError]";
        public const string RequestError = "[API/RequestError]";

        internal DiscordClient()
        {
            var handler = new BifrostEngine()
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };

            ServicePointManager.DefaultConnectionLimit = 10;

            InternalHttpClient = new HttpClient(handler);

            // Set default headers once
            InternalHttpClient.DefaultRequestHeaders.Add("Accept", "*/*");
            InternalHttpClient.DefaultRequestHeaders.Add("User-Agent", UserAgent);
            InternalHttpClient.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate"); // TODO maybe add brotli decompression? that's supposed to be better

            XSuperProperties = ConfigManager.GetXSPJson();
            InternalHttpClient.DefaultRequestHeaders.Add("X-Super-Properties", XSuperProperties);
        }

        public Func<CaptchaRequest, Task<string>> CaptchaHandler;
        private readonly SemaphoreSlim _captchaGate = new SemaphoreSlim(1, 1);

        // Why is SendOnce private now? Because Discord can serve a captcha at any time, and we want to be ready to solve it at any time.

        public async Task<string> Send(string endpoint, HttpMethod httpMethod, string token = null, object data = null, byte[] fileData = null, string fileName = null, Dictionary<string, string> headers = null, CancellationToken ctoken = default, bool solveCaptcha = true)
        {
            string resp = await SendOnce(endpoint, httpMethod, token, data, fileData, fileName, headers, ctoken).ConfigureAwait(false);

            for (int attempt = 0; attempt < 3 && solveCaptcha && CaptchaHandler != null; attempt++)
            {
                JsonObject captcha = ParseCaptcha(resp);
                if (captcha == null) break;

                await _captchaGate.WaitAsync(ctoken).ConfigureAwait(false); // one popup at a time
                try
                {
                    string solved = await CaptchaHandler(new CaptchaRequest
                    {
                        SiteKey = captcha["captcha_sitekey"]?.GetValue<string>(),
                        RqData = captcha["captcha_rqdata"]?.GetValue<string>(),
                        RqToken = captcha["captcha_rqtoken"]?.GetValue<string>(),
                        Service = captcha["captcha_service"]?.GetValue<string>(),
                        Host = "discord.com"
                    }).ConfigureAwait(false);

                    ctoken.ThrowIfCancellationRequested(); // user may have switched channels
                    if (string.IsNullOrEmpty(solved)) return CaptchaCancelled;

                    var retry = headers == null
                        ? new Dictionary<string, string>()
                        : new Dictionary<string, string>(headers); // keeps X-Fingerprint etc.
                    retry["X-Captcha-Key"] = solved;
                    retry["X-Captcha-Rqtoken"] = captcha["captcha_rqtoken"]?.GetValue<string>() ?? "";
                    string session = captcha["captcha_session_id"]?.GetValue<string>();
                    if (session != null) retry["X-Captcha-Session-Id"] = session;

                    resp = await SendOnce(endpoint, httpMethod, token, data, fileData, fileName, retry, ctoken).ConfigureAwait(false);
                }
                finally { _captchaGate.Release(); }
            }
            return resp;
        }

        private static JsonObject ParseCaptcha(string resp)
        {
            if (resp == null || !resp.StartsWith("{") || !resp.Contains("\"captcha_key\"")) return null;
            try
            {
                var obj = JsonNode.Parse(resp) as JsonObject;
                return obj?["captcha_key"] != null ? obj : null;
            }
            catch (JsonException) { return null; }
        }

        private async Task<string> SendOnce(string endpoint, HttpMethod httpMethod, string token = null, object data = null, byte[] fileData = null, string fileName = null, Dictionary<string, string> headers = null, CancellationToken ctoken = default)
        {
            string url = "https://discord.com/api/v" + Core.API_VERSION + "/" + endpoint.TrimStart('/');
            // Trace.WriteLine(url);
            using (var request = new HttpRequestMessage(httpMethod, url))
            {

                if (!string.IsNullOrEmpty(token))
                {
                    try
                    {
                        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(token);
                    }
                    catch (Exception ex)
                    {
                        return $"{ParseError} An error occurred while sending the request: {ex.Message}\n\n$\"[API] URL used when the error occurred: {{url}}";
                    }
                }

                if (headers != null)
                {
                    foreach (var kvp in headers)
                    {
                        request.Headers.TryAddWithoutValidation(kvp.Key, kvp.Value);
                    }
                }

                if (fileData != null && !string.IsNullOrEmpty(fileName))
                {
                    var content = new MultipartFormDataContent
                {
                    { new ByteArrayContent(fileData) { Headers = { { "Content-Type", "application/octet-stream" } } }, "file", fileName }
                };

                    if (data != null)
                    {
                        string jsonData = JsonSerializer.Serialize(data);
                        content.Add(new StringContent(jsonData, Encoding.UTF8, "application/json"), "payload_json");
                    }

                    request.Content = content;
                }
                else if ((httpMethod != HttpMethod.Get) && data != null)
                {
                    string jsonData = JsonSerializer.Serialize(data);
                    request.Content = new StringContent(jsonData, Encoding.UTF8, "application/json");
                }

                try
                {
                    ctoken.ThrowIfCancellationRequested();
                    using (HttpResponseMessage response = await InternalHttpClient.SendAsync(request, ctoken))
                    {
                        return await response.Content.ReadAsStringAsync();
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    return $"{RequestError}{ex.InnerException?.Message ?? ex.Message}\nURL: {url}";
                }
            }
        }
    }
}