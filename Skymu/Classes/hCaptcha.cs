/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the project license agreement.
// If you do not comply with those terms, you may not
// modify or distribute any original code from the project.
/*==========================================================*/
// License: https://skymu.app/license
// SPDX-License-Identifier: AGPL-3.0-or-later
/*==========================================================*/

// TODO(omega): Fix webview instead of using fallback always

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Skymu.AvaloniaTools;
using Skymu.Forms;
using Skymu.Preferences;
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;

namespace Skymu.Captcha
{
    public class hCaptcha
    {
        internal const string TokenPrefix = "captcha_complete:";
        internal const string ErrorPrefix = "captcha_error:";

        private const string CaptchaHtml = // hehe who needs html files when i have string
            @"<!DOCTYPE html>
<html>
<head>
    <title>Beep Boop! Boop Beep?</title>
    <meta name='viewport' content='width=device-width, initial-scale=1'>
    <script src='https://js.hcaptcha.com/1/api.js?onload=onLoad&render=explicit[HOST_QUERY]' async defer></script>
    <style>
        * { padding: 0; margin: 0; }

        body {
            display: table;
            width: 100vw;
            height: 100vh;
            text-align: center;
            background: #FFFFFF;
        }

        #captcha {
            margin-top: 5px;
            display: table-cell;
            vertical-align: middle;
        }

        div > div:nth-child(2) {
            opacity: 0 !important;
            width: 0 !important;
            height: 0 !important;
        }

        @media (prefers-color-scheme: dark) {
            body { background: #2b2b2b; }
        }
    </style>
</head>
<body>
    <script>
        // Different WebView backends expose different JS->C# bridges; try each.
        function sendToHost(msg) {
            try { if (window.invokeCSharpAction) { window.invokeCSharpAction(msg); return; } } catch (e) {}
            try { if (window.chrome && window.chrome.webview) { window.chrome.webview.postMessage(msg); return; } } catch (e) {}
            try { if (window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers.webview) { window.webkit.messageHandlers.webview.postMessage(msg); return; } } catch (e) {}
            try { var callback = '[CALLBACK_URL]'; if (callback) { var img = new Image(); img.src = callback + encodeURIComponent(msg); } } catch (e) {}
        }

        async function onLoad() {
            var theme = '[THEME]';
            var rqdata = '[RQDATA]';

            var renderOpts = {
                sitekey: '[SITEKEY]',
                callback: function (token) { sendToHost('[TOKEN_PREFIX]' + token); },
                'error-callback': function (err) { sendToHost('[ERROR_PREFIX]' + err); }
            };
            if (theme) renderOpts.theme = theme;

            var execOpts = { async: true };
            if (rqdata) execOpts.rqdata = rqdata;

            try {
                var widget = hcaptcha.render('captcha', renderOpts);
                await hcaptcha.execute(widget, execOpts);
            } catch (e) {
                // Rejects if the user dismisses the challenge; the window's Cancel handles that.
                sendToHost('[ERROR_PREFIX]' + (e && e.message ? e.message : e));
            }
        }
    </script>
    <div id='captcha' class='h-captcha'></div>
</body>
</html>";

        private static string JsEscape(string s) =>
            (s ?? string.Empty)
                .Replace("\\", "\\\\")
                .Replace("'", "\\'")
                .Replace("<", "\\x3C") 
                .Replace("\r", "")
                .Replace("\n", "\\n");

        private static string BuildHtml(string siteKey, string rqData, string host, string theme, string callbackUrl)
        {
            string hostQuery = string.IsNullOrWhiteSpace(host)
                ? string.Empty
                : "&host=" + Uri.EscapeDataString(host);

            return CaptchaHtml
                .Replace("[HOST_QUERY]", hostQuery)
                .Replace("[THEME]", JsEscape(theme))
                .Replace("[RQDATA]", JsEscape(rqData))
                .Replace("[SITEKEY]", JsEscape(siteKey))
                .Replace("[TOKEN_PREFIX]", TokenPrefix)
                .Replace("[ERROR_PREFIX]", ErrorPrefix)
                .Replace("[CALLBACK_URL]", JsEscape(callbackUrl ?? string.Empty));
        }

        // Shows the captcha window, Waits for the user, Returns the solved token, Returns null if the window was closed/cancelled.
        public static async Task<string> SolveAsync(
            string siteKey,
            string rqData = null,
            string host = null,
            bool isDarkTheme = false)
        {
            string theme = isDarkTheme ? "dark" : "light";
            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var callbackServer = new CaptchaCallbackServer();
            string browserPath = Path.Combine(Path.GetTempPath(), "skymu-captcha-" + Guid.NewGuid().ToString("N") + ".html");

            try
            {
                string html = BuildHtml(siteKey, rqData, host, theme, callbackServer.Url);
                File.WriteAllText(browserPath, html, new UTF8Encoding(false));
                string browserUrl = new Uri(browserPath).AbsoluteUri;
                await Dispatcher.UIThread.InvokeAsync(() => Show(html, tcs, callbackServer, browserUrl));
                return await tcs.Task.ConfigureAwait(false);
            }
            finally
            {
                callbackServer.Dispose();
                try { File.Delete(browserPath); } catch { }
            }
        }

        private static void Show(string html, TaskCompletionSource<string> tcs, CaptchaCallbackServer callbackServer, string browserUrl)
        {
            CaptchaPage page = new CaptchaPage(html, browserUrl);

            SkinnedWindow frame = new SkinnedWindow(page)
            {
                ButtonLeftEnabled = false,
                ButtonEdgeLeftEnabled = true,
                ButtonEdgeLeftText = "Open in browser",
                HeaderIcon = SkinnedWindow.IconType.Picture,
                HeaderText = "Human verification is required",
                Title = Settings.BrandingName + " - CAPTCHA",
                ButtonRightText = "Cancel",
                Width = 460,
                Height = 470,
            };
            frame.ButtonEdgeLeftAction = () => page.OpenBrowser();
            frame.ButtonRightAction = () => frame.Close();

            page.MessageReceived += msg =>
            {
                if (msg.StartsWith(TokenPrefix, StringComparison.Ordinal))
                {
                    tcs.TrySetResult(msg.Substring(TokenPrefix.Length));
                    Dispatcher.UIThread.Post(() => frame.Close());
                }
                else if (msg.StartsWith(ErrorPrefix, StringComparison.Ordinal))
                {
                    Universal.ShowMessage("hCaptcha error: " + msg.Substring(ErrorPrefix.Length));
                }
            };

            callbackServer.MessageReceived += msg =>
            {
                if (!msg.StartsWith(ErrorPrefix, StringComparison.Ordinal))
                    return;
                Dispatcher.UIThread.Post(() => Universal.ShowMessage("hCaptcha error: " + msg.Substring(ErrorPrefix.Length)));
            };

            _ = callbackServer.TokenTask.ContinueWith(task =>
            {
                if (!task.IsCompletedSuccessfully)
                    return;
                tcs.TrySetResult(task.Result);
                Dispatcher.UIThread.Post(() => frame.Close());
            }, TaskScheduler.Default);

            frame.Closed += (s, e) => tcs.TrySetResult(null);

            AvaloniaHelpers.PresentSkinnedWindow(frame);
        }
    }

    internal class CaptchaPage : UserControl
    {
       // private readonly NativeWebView _webView;
        private readonly string _html;
        private readonly string _browserUrl;
        private readonly TextBox _tokenBox;
        private readonly StackPanel _fallbackPanel;
        private bool _fallbackEnabled;

        public event Action<string> MessageReceived;

        public CaptchaPage(string html, string browserUrl)
        {
            _html = html;
            _browserUrl = browserUrl;

            try
            {
               
              /*  _webView = new NativeWebView
                {
                    Width = 320,
                    Height = 400,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                _webView.WebMessageReceived += (s, e) => MessageReceived?.Invoke(e.Body);*/
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[hCaptcha] Native WebView unavailable: " + ex.Message);
            }

            _tokenBox = new TextBox
            {
                Watermark = "Paste CAPTCHA token",
                Width = 320,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            Button openBrowser = new Button
            {
                Content = "Open in browser",
                Width = 160,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            openBrowser.Click += (s, e) => OpenBrowser();

            Button useToken = new Button
            {
                Content = "Use pasted token",
                Width = 160,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            useToken.Click += (s, e) => SubmitToken();

            _fallbackPanel = new StackPanel
            {
                IsVisible = false,
                Spacing = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = "Complete the CAPTCHA in your browser.", Width = 380 },
                    new TextBlock { Text = "The token should return here automatically.", Width = 380 },
                    openBrowser,
                    _tokenBox,
                    useToken
                }
            };

            Grid content = new Grid();
            //if (_webView != null) content.Children.Add(new Border { Padding = new Thickness(5), Child = _webView });
            content.Children.Add(_fallbackPanel);
            Content = content;

            AttachedToVisualTree += (s, e) =>
            {
                EnableFallback();
                return;
               // if (_webView == null)
              //  {
                    //EnableFallback();
                    //return;
                //}
                //try { _webView.NavigateToString(_html); }
                //catch { EnableFallback(); }
            };
        }

        public void OpenBrowser() => EnableFallback();

        private void EnableFallback()
        {
            if (_fallbackEnabled)
                return;
            _fallbackEnabled = true;
           // if (_webView != null) _webView.IsVisible = false;
            _fallbackPanel.IsVisible = true;
            try { Universal.OpenURL(_browserUrl); }
            catch (Exception ex) { Universal.ShowMessage("Could not open browser: " + ex.Message); }
        }

        private void SubmitToken()
        {
            string token = _tokenBox.Text?.Trim();
            if (string.IsNullOrEmpty(token))
                return;
            if (token.StartsWith(hCaptcha.TokenPrefix, StringComparison.Ordinal))
                token = token.Substring(hCaptcha.TokenPrefix.Length);
            MessageReceived?.Invoke(hCaptcha.TokenPrefix + token);
        }
    }

    internal sealed class CaptchaCallbackServer : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly string _state = Guid.NewGuid().ToString("N");
        private readonly TaskCompletionSource<string> _token = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _disposed;

        public event Action<string> MessageReceived;

        public Task<string> TokenTask => _token.Task;
        public string Url { get; }

        public CaptchaCallbackServer()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            Url = $"http://127.0.0.1:{port}/submit?state={_state}&msg=";
            _ = ListenAsync();
        }

        private async Task ListenAsync()
        {
            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    TcpClient client;
                    try { client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false); }
                    catch (ObjectDisposedException) { break; }
                    catch (SocketException) { break; }
                    _ = HandleClientAsync(client);
                }
            }
            catch (Exception ex) { Debug.WriteLine("[hCaptcha] Callback listener failed: " + ex.Message); }
        }

        private async Task HandleClientAsync(TcpClient client)
        {
            try
            {
                using (client)
                {
                    NetworkStream stream = client.GetStream();
                    byte[] buffer = new byte[4096];
                    int read = await stream.ReadAsync(buffer, 0, buffer.Length, _cts.Token).ConfigureAwait(false);
                    string request = Encoding.ASCII.GetString(buffer, 0, read);
                    string[] requestParts = request.Split(' ');
                    if (requestParts.Length > 1)
                    {
                        string target = requestParts[1];
                        int queryIndex = target.IndexOf('?');
                        string query = queryIndex >= 0 ? target.Substring(queryIndex + 1) : string.Empty;
                        string state = null;
                        string message = null;
                        foreach (string pair in query.Split('&'))
                        {
                            string[] kv = pair.Split(new[] { '=' }, 2);
                            if (kv.Length != 2)
                                continue;
                            string key = Uri.UnescapeDataString(kv[0]);
                            string value = Uri.UnescapeDataString(kv[1]);
                            if (key == "state") state = value;
                            else if (key == "msg") message = value;
                        }
                        if (string.Equals(state, _state, StringComparison.Ordinal) && !string.IsNullOrEmpty(message))
                        {
                            MessageReceived?.Invoke(message);
                            if (message.StartsWith(hCaptcha.TokenPrefix, StringComparison.Ordinal))
                                _token.TrySetResult(message.Substring(hCaptcha.TokenPrefix.Length));
                        }
                    }
                    byte[] response = Encoding.ASCII.GetBytes("HTTP/1.1 204 No Content\r\nConnection: close\r\nContent-Length: 0\r\n\r\n");
                    await stream.WriteAsync(response, 0, response.Length).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Debug.WriteLine("[hCaptcha] Callback request failed: " + ex.Message); }
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            try { _listener.Stop(); } catch { }
            _cts.Cancel();
            _cts.Dispose();
        }
    }
}