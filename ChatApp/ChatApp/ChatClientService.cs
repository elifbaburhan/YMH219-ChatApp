using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ChatApp
{
    public class ChatClientService : IDisposable
    {
        private TcpClient? _client;
        private StreamReader? _reader;
        private StreamWriter? _writer;
        private CancellationTokenSource? _cts;
        private readonly SemaphoreSlim _writeLock = new SemaphoreSlim(1, 1);

        public bool IsConnected { get; private set; }
        public string Username { get; private set; } = string.Empty;

        public event Action<ChatMessage>? MessageReceived;
        public event Action<string>? ConnectionStatusChanged;
        public event Action<string>? ErrorOccurred;

        public async Task ConnectAsync(string host, int port, string username)
        {
            if (IsConnected)
                return;

            Username = string.IsNullOrWhiteSpace(username) ? "Kullanıcı" : username.Trim();
            _cts = new CancellationTokenSource();

            try
            {
                _client = new TcpClient();
                await _client.ConnectAsync(host, port, _cts.Token);

                NetworkStream stream = _client.GetStream();
                _reader = new StreamReader(stream, Encoding.UTF8);
                _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };

                IsConnected = true;
                ConnectionStatusChanged?.Invoke($"Bağlı ({Username} -> {host}:{port})");

                await _writer.WriteLineAsync($"JOIN|{Username}");
                _ = ReceiveLoopAsync(_cts.Token);
            }
            catch (OperationCanceledException)
            {
                DisconnectInternal("Bağlantı iptal edildi.");
            }
            catch (SocketException ex)
            {
                DisconnectInternal("Bağlantı kurulamadı.");
                ErrorOccurred?.Invoke($"Ağ bağlantı hatası: {ex.Message}");
            }
            catch (Exception ex)
            {
                DisconnectInternal("Bağlantı başarısız.");
                ErrorOccurred?.Invoke($"Bağlantı hatası: {ex.Message}");
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested && _reader != null)
                {
                    string? line = await _reader.ReadLineAsync(token);
                    if (line == null)
                    {
                        DisconnectInternal("Sunucu bağlantıyı kapattı.");
                        ErrorOccurred?.Invoke("Sunucu ile bağlantı kesildi.");
                        return;
                    }

                    if (ChatMessage.TryFromWireFormat(line, out ChatMessage? msg) && msg != null)
                    {
                        MessageReceived?.Invoke(msg);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                DisconnectInternal("Bağlantı kapatıldı.");
            }
            catch (IOException)
            {
                DisconnectInternal("Bağlantı koptu.");
                ErrorOccurred?.Invoke("Sunucu bağlantısı beklenmedik şekilde koptu.");
            }
            catch (Exception ex)
            {
                DisconnectInternal("Bağlantı hatası.");
                ErrorOccurred?.Invoke($"Veri alma hatası: {ex.Message}");
            }
        }

        public async Task SendMessageAsync(string text)
        {
            if (!IsConnected || _writer == null || string.IsNullOrWhiteSpace(text))
                return;

            try
            {
                var msg = new ChatMessage(Username, text.Trim(), ChatMessageType.Chat);
                await _writeLock.WaitAsync();
                try
                {
                    await _writer.WriteLineAsync(msg.ToWireFormat());
                }
                finally
                {
                    _writeLock.Release();
                }
            }
            catch (Exception ex)
            {
                DisconnectInternal("Bağlantı koptu.");
                ErrorOccurred?.Invoke($"Mesaj gönderilemedi: {ex.Message}");
            }
        }

        public void Disconnect()
        {
            DisconnectInternal("Bağlantı kesildi.");
        }

        private void DisconnectInternal(string statusText)
        {
            bool wasConnected = IsConnected;
            IsConnected = false;

            try
            {
                _cts?.Cancel();
            }
            catch
            {
                // Yoksayılır.
            }

            try
            {
                _writer?.Dispose();
                _reader?.Dispose();
                _client?.Close();
                _client?.Dispose();
            }
            catch
            {
                // Yoksayılır.
            }

            _writer = null;
            _reader = null;
            _client = null;

            if (wasConnected || statusText == "Bağlantı kesildi.")
            {
                ConnectionStatusChanged?.Invoke(statusText);
            }
        }

        public void Dispose()
        {
            DisconnectInternal("Bağlantı kapatıldı.");
            _cts?.Dispose();
            _writeLock.Dispose();
        }
    }
}