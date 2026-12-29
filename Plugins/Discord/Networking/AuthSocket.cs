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
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yggdrasil.Models;
using System.Threading;
using System.Threading.Tasks;
using managed_ws = System.Net.WebSockets.Managed;

namespace Discord.Networking
{


    internal class AuthSocket : IDisposable
    {
        private managed_ws.ClientWebSocket WSClient = null;
        private CancellationTokenSource _receiveCts;
        private managed_ws.ClientWebSocket _connectingClient;
        private CancellationTokenSource _connectingCts;
        private TaskCompletionSource<bool> _startTcs;
        private readonly object _gate = new object();
        private bool _disposed;
        internal event EventHandler<string> QRCodeGenerated;
        internal event EventHandler PendingMobileVerification;
        internal event EventHandler<string> TokenRecieved;
        internal Func<CaptchaRequest, Task<string>> CaptchaHandler { get; set; }
        private const string gatewayUrl = "wss://remote-auth-gateway.discord.gg/?v=2";
        private const string authUrl = "https://discord.com/ra/";

        private RSAParameters _cryptoKeyParams;

        public string GenerateEncodedKey()
        {
            using (var rsa = new RSACryptoServiceProvider(2048))
            {
                _cryptoKeyParams = rsa.ExportParameters(true);
            }
            var publicParams = _cryptoKeyParams;
            publicParams.D = null;
            publicParams.P = null;
            publicParams.Q = null;
            publicParams.DP = null;
            publicParams.DQ = null;
            publicParams.InverseQ = null;

            byte[] spki = EncodeSubjectPublicKeyInfo(publicParams);
            return Convert.ToBase64String(spki);
        }

        private byte[] DecryptOaepSha256(byte[] data)
        {
            var p = _cryptoKeyParams;
            int keySize = p.Modulus.Length;

            byte[] cBytes = (byte[])data.Clone();
            Array.Reverse(cBytes);
            // ensure positive
            if (cBytes[cBytes.Length - 1] >= 0x80)
                Array.Resize(ref cBytes, cBytes.Length + 1);

            byte[] dBytes = (byte[])p.D.Clone();
            Array.Reverse(dBytes);
            if (dBytes[dBytes.Length - 1] >= 0x80)
                Array.Resize(ref dBytes, dBytes.Length + 1);

            byte[] mBytes = (byte[])p.Modulus.Clone();
            Array.Resize(ref mBytes, mBytes.Length);
            Array.Reverse(mBytes);
            if (mBytes[mBytes.Length - 1] >= 0x80)
                Array.Resize(ref mBytes, mBytes.Length + 1);

            var c = new System.Numerics.BigInteger(cBytes);
            var d = new System.Numerics.BigInteger(dBytes);
            var modulus = new System.Numerics.BigInteger(mBytes);

            var result = System.Numerics.BigInteger.ModPow(c, d, modulus);

            // convert back to big-endian fixed keySize
            byte[] em = result.ToByteArray();
            Array.Reverse(em);
            if (em[0] == 0x00)
                em = em.Skip(1).ToArray();

            // pad to keySize if result was smaller
            if (em.Length < keySize)
            {
                byte[] padded = new byte[keySize];
                Array.Copy(em, 0, padded, keySize - em.Length, em.Length);
                em = padded;
            }

            return OaepSha256Decode(em);
        }

        private byte[] OaepSha256Decode(byte[] em)
        {
            using (var sha256 = SHA256.Create())
            {
                int hLen = 32; // SHA256 output length
                byte[] maskedSeed = em.Skip(1).Take(hLen).ToArray();
                byte[] maskedDB = em.Skip(1 + hLen).ToArray();

                byte[] seedMask = MGF1SHA256(maskedDB, hLen);
                byte[] seed = XorBytes(maskedSeed, seedMask);

                byte[] dbMask = MGF1SHA256(seed, maskedDB.Length);
                byte[] db = XorBytes(maskedDB, dbMask);

                // skip lHash  then find 0x01
                int msgStart = hLen;
                while (msgStart < db.Length && db[msgStart] == 0x00)
                    msgStart++;
                if (db[msgStart] != 0x01)
                    throw new CryptographicException("OAEP decode failed");
                msgStart++;

                return db.Skip(msgStart).ToArray();
            }
        }

        private byte[] MGF1SHA256(byte[] seed, int length)
        {
            using (var sha256 = SHA256.Create())
            {
                var result = new System.Collections.Generic.List<byte>();
                int counter = 0;
                while (result.Count < length)
                {
                    byte[] c = new byte[4];
                    c[0] = (byte)(counter >> 24);
                    c[1] = (byte)(counter >> 16);
                    c[2] = (byte)(counter >> 8);
                    c[3] = (byte)(counter);
                    result.AddRange(sha256.ComputeHash(Concat(seed, c)));
                    counter++;
                }
                return result.Take(length).ToArray();
            }
        }

        private byte[] XorBytes(byte[] a, byte[] b)
        {
            byte[] result = new byte[a.Length];
            for (int i = 0; i < a.Length; i++)
                result[i] = (byte)(a[i] ^ b[i]);
            return result;
        }

        private byte[] Reverse(byte[] data)
        {
            byte[] copy = (byte[])data.Clone();
            Array.Reverse(copy);
            return copy;
        }

        private byte[] EncodeSubjectPublicKeyInfo(RSAParameters p)
        {
            byte[] modulus = EncodeIntegerBigEndian(p.Modulus);
            byte[] exponent = EncodeIntegerBigEndian(p.Exponent);

            byte[] rsaKey = DerSequence(Concat(modulus, exponent));

            byte[] bitString = DerBitString(rsaKey);

            byte[] oid = new byte[]
            {
                0x30,
                0x0D,
                0x06,
                0x09,
                0x2A,
                0x86,
                0x48,
                0x86,
                0xF7,
                0x0D,
                0x01,
                0x01,
                0x01,
                0x05,
                0x00,
            };

            return DerSequence(Concat(oid, bitString));
        }

        private byte[] EncodeIntegerBigEndian(byte[] value)
        {
            // prepend 0x00 if high bit set to keep it positive
            bool needsPad = (value[0] & 0x80) != 0;
            byte[] content = needsPad ? new byte[value.Length + 1] : value;
            if (needsPad)
                Buffer.BlockCopy(value, 0, content, 1, value.Length);

            return Concat(new byte[] { 0x02 }, DerLength(content.Length), content);
        }

        public bool IsDisposed
        {
            get { lock (_gate) return _disposed; }
        }

        public bool TrySubscribeQRCodeGenerated(EventHandler<string> handler)
        {
            lock (_gate)
            {
                if (_disposed)
                    return false;
                QRCodeGenerated += handler;
                return true;
            }
        }

        public void UnsubscribeQRCodeGenerated(EventHandler<string> handler)
        {
            lock (_gate)
                QRCodeGenerated -= handler;
        }

        public bool TrySubscribeTokenRecieved(EventHandler<string> handler)
        {
            lock (_gate)
            {
                if (_disposed)
                    return false;
                TokenRecieved += handler;
                return true;
            }
        }

        public void UnsubscribeTokenRecieved(EventHandler<string> handler)
        {
            lock (_gate)
                TokenRecieved -= handler;
        }

        public void Dispose()
        {
            CancellationTokenSource receiveCts;
            CancellationTokenSource connectingCts;
            managed_ws.ClientWebSocket socket;
            managed_ws.ClientWebSocket connectingClient;
            EventHandler<string> qrHandler;
            EventHandler pendingHandler;
            EventHandler<string> tokenHandler;

            lock (_gate)
            {
                if (_disposed)
                    return;
                _disposed = true;
                receiveCts = _receiveCts;
                connectingCts = _connectingCts;
                _receiveCts = null;
                socket = WSClient;
                connectingClient = _connectingClient;
                WSClient = null;
                qrHandler = QRCodeGenerated;
                pendingHandler = PendingMobileVerification;
                tokenHandler = TokenRecieved;
                QRCodeGenerated = null;
                PendingMobileVerification = null;
                TokenRecieved = null;
            }

            receiveCts?.Cancel();
            connectingCts?.Cancel();
            try { socket?.Abort(); } catch { }
            try { socket?.Dispose(); } catch { }
            try { connectingClient?.Abort(); } catch { }
            try { connectingClient?.Dispose(); } catch { }

            try { qrHandler?.Invoke(this, "discord-shutdown"); } catch { }
            try { pendingHandler?.Invoke(this, EventArgs.Empty); } catch { }
            try { tokenHandler?.Invoke(this, null); } catch { }
        }

        private byte[] DerSequence(byte[] content) =>
            Concat(new byte[] { 0x30 }, DerLength(content.Length), content);

        private byte[] DerBitString(byte[] content) =>
            Concat(
                new byte[] { 0x03 },
                DerLength(content.Length + 1),
                new byte[] { 0x00 },
                content
            );

        private byte[] DerLength(int length)
        {
            if (length < 0x80)
                return new byte[] { (byte)length };
            if (length < 0x100)
                return new byte[] { 0x81, (byte)length };
            return new byte[] { 0x82, (byte)(length >> 8), (byte)(length & 0xFF) };
        }

        private byte[] Concat(params byte[][] arrays)
        {
            int total = 0;
            foreach (var a in arrays)
                total += a.Length;
            byte[] result = new byte[total];
            int offset = 0;
            foreach (var a in arrays)
            {
                Buffer.BlockCopy(a, 0, result, offset, a.Length);
                offset += a.Length;
            }
            return result;
        }

        public string DecryptNonce(string encNonce)
        {
            byte[] encBytes = Convert.FromBase64String(encNonce);
            byte[] plainBytes = DecryptOaepSha256(encBytes);

            return Convert
                .ToBase64String(plainBytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        public string DecryptRSA(string base64Input)
        {
            Debug.WriteLine(base64Input);
            byte[] encBytes = Convert.FromBase64String(base64Input);
            byte[] plainBytes = DecryptOaepSha256(encBytes);
            return Encoding.UTF8.GetString(plainBytes);
        }

        public Task<bool> StartSocket()
        {
            TaskCompletionSource<bool> startTcs;
            lock (_gate)
            {
                if (_disposed)
                    return Task.FromResult(false);
                if (WSClient != null)
                    return Task.FromResult(true);
                if (_startTcs != null)
                    return _startTcs.Task;
                startTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _startTcs = startTcs;
            }

            _ = ConnectSocket(startTcs);
            return startTcs.Task;
        }

        private async Task ConnectSocket(TaskCompletionSource<bool> startTcs)
        {
            var cts = new CancellationTokenSource();
            var client = new managed_ws.ClientWebSocket();

            lock (_gate)
            {
                if (_disposed)
                {
                    cts.Dispose();
                    client.Dispose();
                    startTcs.TrySetResult(false);
                    return;
                }
                _connectingClient = client;
                _connectingCts = cts;
            }

            bool adopted = false;
            try
            {
                client.Options.SetRequestHeader("Origin", "https://discord.com");
                await client.ConnectAsync(new Uri(gatewayUrl), cts.Token);

                lock (_gate)
                {
                    if (_disposed || WSClient != null)
                    {
                        startTcs.TrySetResult(!_disposed && WSClient != null);
                        return;
                    }
                    WSClient = client;
                    _receiveCts = cts;
                    adopted = true;
                }

                _ = ReceiveMessages(client, cts);
                startTcs.TrySetResult(true);
            }
            catch (OperationCanceledException) when (IsDisposed || cts.IsCancellationRequested)
            {
                startTcs.TrySetResult(false);
            }
            catch (Exception ex)
            {
                startTcs.TrySetException(ex);
            }
            finally
            {
                lock (_gate)
                {
                    if (ReferenceEquals(_connectingClient, client))
                        _connectingClient = null;
                    if (ReferenceEquals(_connectingCts, cts))
                        _connectingCts = null;
                    if (ReferenceEquals(_startTcs, startTcs))
                        _startTcs = null;
                }

                if (!adopted)
                {
                    cts.Cancel();
                    cts.Dispose();
                    client.Dispose();
                }
            }
        }

        private bool TryGetReceiveState(out managed_ws.ClientWebSocket socket, out CancellationToken token)
        {
            lock (_gate)
            {
                if (!_disposed && WSClient != null && _receiveCts != null)
                {
                    socket = WSClient;
                    token = _receiveCts.Token;
                    return true;
                }
            }

            socket = null;
            token = CancellationToken.None;
            return false;
        }

        private async Task ReceiveMessages(managed_ws.ClientWebSocket socket, CancellationTokenSource cts)
        {
            var buffer = new byte[4096];
            var cancellationToken = cts.Token;
            bool closed = false;
            try
            {
                while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
                {
                    var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        closed = true;
                        try { await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, string.Empty, CancellationToken.None); } catch { }
                        break;
                    }

                    string message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    HandleMessage(message);
                }

                if (!cancellationToken.IsCancellationRequested && socket.State != WebSocketState.Open)
                    closed = true;
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Debug.WriteLine($"AuthSocket receive error: {ex.Message}"); }
            finally
            {
                EventHandler<string> qrHandler = null;
                lock (_gate)
                {
                    if (ReferenceEquals(WSClient, socket))
                    {
                        WSClient = null;
                        if (ReferenceEquals(_receiveCts, cts))
                            _receiveCts = null;
                    }
                    if (closed && !_disposed)
                        qrHandler = QRCodeGenerated;
                }

                if (!_disposed)
                    cts.Cancel();
                try { socket.Dispose(); } catch { }
                try { qrHandler?.Invoke(this, "discord-close"); } catch { }
            }
        }

        public async Task SendAuthPayload()
        {
            if (!TryGetReceiveState(out var socket, out var token))
                return;

            string encodedKey = GenerateEncodedKey();
            Debug.WriteLine($"Sending public key: {encodedKey}");

            var payload = new { op = "init", encoded_public_key = encodedKey };
            string json = JsonSerializer.Serialize(payload);
            Debug.WriteLine($"Full init payload: {json}");

            byte[] bytes = Encoding.UTF8.GetBytes(json);
            try
            {
                await socket.SendAsync(
                    new ArraySegment<byte>(bytes),
                    WebSocketMessageType.Text,
                    true,
                    token
                );
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Debug.WriteLine("Auth payload failed: " + ex.Message); }
        }

        private async void HandleNonceProof(string data)
        {
            try
            {
                if (!TryGetReceiveState(out var socket, out var token))
                    return;

                var json = JsonObject.Parse(data);
                string encryptedNonce = json["encrypted_nonce"]?.GetValue<string>();
                string nonce = DecryptNonce(encryptedNonce);
                var payload = new { op = "nonce_proof", nonce = nonce };
                string jpayload = JsonSerializer.Serialize(payload);
                byte[] bytes = Encoding.UTF8.GetBytes(jpayload);

                await socket.SendAsync(
                    new ArraySegment<byte>(bytes),
                    WebSocketMessageType.Text,
                    true,
                    token
                );
            }
            catch (Exception ex) { Debug.WriteLine("Nonce proof failed: " + ex); }
        }

        private void HandleQRCode(string data)
        {
            var json = JsonObject.Parse(data);
            string fingerprintQR = json["fingerprint"]?.GetValue<string>();
            string fullRA = authUrl + fingerprintQR;

            QRCodeGenerated?.Invoke(this, fullRA);
        }

        private void HandleQRUpdate()
        {
            PendingMobileVerification?.Invoke(this, null);
        }

        private async void HandleQRLogin(string data)
        {
            try
            {
                if (!TryGetReceiveState(out _, out var receiveToken))
                {
                    TokenRecieved?.Invoke(this, null);
                    return;
                }

                var json = JsonNode.Parse(data);
                string ticket = json["ticket"]?.GetValue<string>();
                var ticketPayload = new { ticket };

                Dictionary<string, string> headers = null;

                for (int attempt = 0; attempt < 3; attempt++)
                {
                    string response = await Core.Client.Send(
                        "users/@me/remote-auth/login",
                        HttpMethod.Post,
                        data: ticketPayload,
                        headers: headers,
                        ctoken: receiveToken
                    );

                    JsonNode node = JsonNode.Parse(response);

                    string captcha = node?["captcha_key"]?[0]?.GetValue<string>();
                    if (captcha == "captcha-required" || captcha == "invalid-response")
                    {
                        if (CaptchaHandler == null) { TokenRecieved?.Invoke(this, null); return; }
                        ;

                        string token = await CaptchaHandler(new CaptchaRequest
                        {
                            SiteKey = node["captcha_sitekey"]?.GetValue<string>(),
                            RqData = node["captcha_rqdata"]?.GetValue<string>(),
                            RqToken = node["captcha_rqtoken"]?.GetValue<string>(),
                            Service = node["captcha_service"]?.GetValue<string>(),
                            Host = "discord.com"
                        });

                        if (token == null) { TokenRecieved?.Invoke(this, null); return; }
                        ; // user cancelled

                        headers = new Dictionary<string, string>
                        {
                            ["X-Captcha-Key"] = token,
                            ["X-Captcha-Rqtoken"] = node["captcha_rqtoken"]?.GetValue<string>() ?? ""
                        };
                        continue; // retry with the solved captcha
                    }

                    string encToken = node?["encrypted_token"]?.GetValue<string>();
                    if (encToken == null) { return; }

                    TokenRecieved?.Invoke(this, DecryptRSA(encToken));
                    return;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Debug.WriteLine("QR login failed: " + ex);
            }
        }

        private void HandleMessage(string data)
        {
            var json = JsonObject.Parse(data);
            string op = json["op"]?.GetValue<string>() ?? string.Empty;

            switch (op)
            {
                case "hello":
                    _ = SendAuthPayload();
                    break;
                case "nonce_proof":
                    HandleNonceProof(data);
                    break;
                case "pending_remote_init":
                    HandleQRCode(data);
                    break;
                case "pending_ticket":
                    HandleQRUpdate();
                    break;
                case "pending_login":
                    HandleQRLogin(data);
                    break;
                default:
                    break;
            }
        }
    }
}
