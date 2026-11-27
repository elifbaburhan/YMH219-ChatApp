using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ChatApp
{
    public class ChatServerService : IDisposable
    {
        private sealed class ClientSession
        {
            public string Id { get; } = Guid.NewGuid().ToString("N")[..8];
            public string Username { get; set; } = "İstemci";
            public TcpClient TcpClient { get; }
            public StreamReader Reader { get; }
            public StreamWriter Writer { get; }
            public SemaphoreSlim WriteLock { get; } = new SemaphoreSlim(1, 1);

            public ClientSession(TcpClient client)
            {
                TcpClient = client;
                NetworkStream stream = client.GetStream();
                Reader = new StreamReader(stream, Encoding.UTF8);
                Writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
            }
        }

        private readonly object _clientsLock = new object();
        private readonly List<ClientSession> _clients = new List<ClientSession>();
        private TcpListener? _listener;
        private CancellationTokenSource? _cts;

        public bool IsRunning { get; private set; }

        public event Action<ChatMessage>? MessageLogged;
        public event Action<IReadOnlyList<string>>? ClientListChanged;
        public event Action<string>? ServerStopped;

        public async Task StartAsync(int port)
        {
            if (IsRunning)
                return;

            _cts = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start();
            IsRunning = true;

            PublishLog(new ChatMessage("Sunucu", $"Sunucu {port} portunda dinlemeye başladı.", ChatMessageType.System));
            PublishClientList();

            try
            {
                while (!_cts.Token.IsCancellationRequested)
                {
                    TcpClient tcpClient = await _listener.AcceptTcpClientAsync(_cts.Token);
                    var session = new ClientSession(tcpClient);

                    lock (_clientsLock)
                    {
                        _clients.Add(session);
                    }

                    _ = HandleClientAsync(session, _cts.Token);
                }
            }
            catch (OperationCanceledException)
            {
                // Sunucu normal şekilde durduruldu.
            }
            catch (Exception ex)
            {
                PublishLog(new ChatMessage("Sunucu", $"Dinleme hatası: {ex.Message}", ChatMessageType.System));
            }
            finally
            {
                StopInternal(notifyStopped: true);
            }
        }

        private async Task HandleClientAsync(ClientSession session, CancellationToken token)
        {
            try
            {
                string? firstLine = await session.Reader.ReadLineAsync(token);
                if (firstLine == null)
                {
                    await RemoveClientAsync(session, "Bağlantı erken kapandı.");
                    return;
                }

                if (firstLine.StartsWith("JOIN|", StringComparison.Ordinal))
                {
                    string requestedName = firstLine.Substring(5).Trim();
                    session.Username = EnsureUniqueUsername(string.IsNullOrWhiteSpace(requestedName) ? $"Kullanıcı_{session.Id}" : requestedName);
                }
                else
                {
                    session.Username = EnsureUniqueUsername($"Kullanıcı_{session.Id}");
                }

                PublishClientList();
                var joinMsg = new ChatMessage("Sistem", $"{session.Username} sohbete katıldı.", ChatMessageType.System);
                PublishLog(joinMsg);
                await BroadcastAsync(joinMsg);

                while (!token.IsCancellationRequested)
                {
                    string? line = await session.Reader.ReadLineAsync(token);
                    if (line == null)
                    {
                        break;
                    }

                    if (ChatMessage.TryFromWireFormat(line, out ChatMessage? incoming) && incoming != null)
                    {
                        var chatMsg = new ChatMessage(session.Username, incoming.Content, ChatMessageType.Chat, incoming.Timestamp);
                        PublishLog(chatMsg);
                        await BroadcastAsync(chatMsg);
                    }
                }

                await RemoveClientAsync(session, $"{session.Username} bağlantıyı kapattı.");
            }
            catch (OperationCanceledException)
            {
                await RemoveClientAsync(session, null);
            }
            catch (IOException)
            {
                await RemoveClientAsync(session, $"{session.Username} bağlantısı koptu.");
            }
            catch (Exception ex)
            {
                await RemoveClientAsync(session, $"{session.Username} istemci hatası: {ex.Message}");
            }
        }

        private string EnsureUniqueUsername(string baseName)
        {
            lock (_clientsLock)
            {
                string candidate = baseName;
                int counter = 2;
                while (_clients.Any(c => string.Equals(c.Username, candidate, StringComparison.OrdinalIgnoreCase)))
                {
                    candidate = $"{baseName}_{counter}";
                    counter++;
                }
                return candidate;
            }
        }

        public async Task BroadcastAsync(ChatMessage message)
        {
            List<ClientSession> snapshot;
            lock (_clientsLock)
            {
                snapshot = _clients.ToList();
            }

            string wire = message.ToWireFormat();
            foreach (var client in snapshot)
            {
                try
                {
                    await client.WriteLock.WaitAsync();
                    try
                    {
                        await client.Writer.WriteLineAsync(wire);
                    }
                    finally
                    {
                        client.WriteLock.Release();
                    }
                }
                catch
                {
                    // Yazma sırasında kopan istemci ilgili okuma döngüsünde temizlenir.
                }
            }
        }

        private async Task RemoveClientAsync(ClientSession session, string? reason)
        {
            bool removed = false;
            lock (_clientsLock)
            {
                removed = _clients.Remove(session);
            }

            try
            {
                session.TcpClient.Close();
            }
            catch
            {
                // Kapatma hatası yoksayılır.
            }

            if (removed)
            {
                PublishClientList();
                if (!string.IsNullOrWhiteSpace(reason))
                {
                    var leaveMsg = new ChatMessage("Sistem", reason, ChatMessageType.System);
                    PublishLog(leaveMsg);
                    await BroadcastAsync(leaveMsg);
                }
            }
        }

        public void Stop()
        {
            StopInternal(notifyStopped: true);
        }

        private void StopInternal(bool notifyStopped)
        {
            if (!IsRunning && _listener == null)
                return;

            IsRunning = false;
            try
            {
                _cts?.Cancel();
            }
            catch
            {
                // İptal hatası yoksayılır.
            }

            try
            {
                _listener?.Stop();
            }
            catch
            {
                // Dinleyici durdurma hatası yoksayılır.
            }

            List<ClientSession> remaining;
            lock (_clientsLock)
            {
                remaining = _clients.ToList();
                _clients.Clear();
            }

            foreach (var client in remaining)
            {
                try
                {
                    client.TcpClient.Close();
                }
                catch
                {
                    // Yoksayılır.
                }
            }

            PublishClientList();
            PublishLog(new ChatMessage("Sunucu", "Sunucu durduruldu.", ChatMessageType.System));

            if (notifyStopped)
            {
                ServerStopped?.Invoke("Sunucu durduruldu.");
            }
        }

        private void PublishLog(ChatMessage message)
        {
            MessageLogged?.Invoke(message);
        }

        private void PublishClientList()
        {
            List<string> names;
            lock (_clientsLock)
            {
                names = _clients.Select(c => c.Username).ToList();
            }
            ClientListChanged?.Invoke(names);
        }

        public void Dispose()
        {
            StopInternal(notifyStopped: false);
            _cts?.Dispose();
        }
    }
}