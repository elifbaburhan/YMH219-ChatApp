using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ChatApp
{
    public partial class Form1 : Form
    {
        private readonly ChatServerService _server = new ChatServerService();
        private readonly ChatClientService _client = new ChatClientService();

        private TextBox _txtHost = null!;
        private NumericUpDown _numPort = null!;
        private Button _btnStartServer = null!;
        private Button _btnStopServer = null!;
        private Label _lblServerStatus = null!;

        private TextBox _txtUsername = null!;
        private Button _btnConnect = null!;
        private Button _btnDisconnect = null!;
        private Label _lblClientStatus = null!;

        private RichTextBox _rtbMessages = null!;
        private ListBox _lstClients = null!;
        private TextBox _txtInput = null!;
        private Button _btnSend = null!;

        public Form1()
        {
            InitializeComponent();
            BuildUi();
            WireEvents();
            UpdateControlsState();
        }

        private void BuildUi()
        {
            Text = "YMH219 - TCP ChatApp (Sunucu & İstemci)";
            ClientSize = new Size(820, 540);
            MinimumSize = new Size(740, 480);
            StartPosition = FormStartPosition.CenterScreen;

            // Sunucu paneli
            var grpServer = new GroupBox
            {
                Text = "Sunucu Kontrolü",
                Location = new Point(12, 10),
                Size = new Size(796, 62),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            grpServer.Controls.Add(new Label { Text = "Port:", Location = new Point(14, 26), Size = new Size(36, 20) });
            _numPort = new NumericUpDown
            {
                Location = new Point(54, 23),
                Size = new Size(80, 25),
                Minimum = 1024,
                Maximum = 65535,
                Value = 5000
            };

            _btnStartServer = new Button { Text = "Sunucuyu Başlat", Location = new Point(146, 21), Size = new Size(125, 28) };
            _btnStopServer = new Button { Text = "Sunucuyu Durdur", Location = new Point(279, 21), Size = new Size(125, 28) };
            _lblServerStatus = new Label
            {
                Text = "Sunucu Durumu: Kapalı",
                Location = new Point(418, 26),
                Size = new Size(360, 22),
                ForeColor = Color.Firebrick,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            grpServer.Controls.AddRange(new Control[] { _numPort, _btnStartServer, _btnStopServer, _lblServerStatus });

            // İstemci paneli
            var grpClient = new GroupBox
            {
                Text = "İstemci Bağlantısı",
                Location = new Point(12, 78),
                Size = new Size(796, 62),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            grpClient.Controls.Add(new Label { Text = "Sunucu:", Location = new Point(14, 26), Size = new Size(52, 20) });
            _txtHost = new TextBox { Text = "127.0.0.1", Location = new Point(68, 23), Size = new Size(110, 25) };

            grpClient.Controls.Add(new Label { Text = "Kullanıcı:", Location = new Point(188, 26), Size = new Size(58, 20) });
            _txtUsername = new TextBox { Text = "Kullanıcı1", Location = new Point(248, 23), Size = new Size(115, 25) };

            _btnConnect = new Button { Text = "Bağlan", Location = new Point(373, 21), Size = new Size(85, 28) };
            _btnDisconnect = new Button { Text = "Ayrıl", Location = new Point(464, 21), Size = new Size(75, 28) };

            _lblClientStatus = new Label
            {
                Text = "İstemci: Bağlı değil",
                Location = new Point(548, 26),
                Size = new Size(235, 22),
                ForeColor = Color.Firebrick,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            grpClient.Controls.AddRange(new Control[] { _txtHost, _txtUsername, _btnConnect, _btnDisconnect, _lblClientStatus });

            // Mesaj alanı ve bağlı istemci listesi
            _rtbMessages = new RichTextBox
            {
                Location = new Point(12, 148),
                Size = new Size(590, 330),
                ReadOnly = true,
                Font = new Font("Consolas", 10f),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            var grpUsers = new GroupBox
            {
                Text = "Bağlı İstemciler",
                Location = new Point(610, 148),
                Size = new Size(198, 330),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right
            };

            _lstClients = new ListBox
            {
                Location = new Point(10, 22),
                Size = new Size(178, 296),
                Font = new Font("Segoe UI", 9.5f),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            grpUsers.Controls.Add(_lstClients);

            // Mesaj gönderme satırı
            _txtInput = new TextBox
            {
                Location = new Point(12, 488),
                Size = new Size(696, 32),
                Font = new Font("Segoe UI", 10.5f),
                PlaceholderText = "Mesajınızı yazın ve Enter veya Gönder'e basın...",
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            _txtInput.KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    await SendCurrentMessageAsync();
                }
            };

            _btnSend = new Button
            {
                Text = "Gönder",
                Location = new Point(716, 488),
                Size = new Size(92, 32),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right
            };
            _btnSend.Click += async (_, _) => await SendCurrentMessageAsync();

            Controls.AddRange(new Control[] { grpServer, grpClient, _rtbMessages, grpUsers, _txtInput, _btnSend });
        }

        private void WireEvents()
        {
            _btnStartServer.Click += async (_, _) =>
            {
                int port = (int)_numPort.Value;
                _lblServerStatus.Text = $"Sunucu Durumu: Aktif (Port {port})";
                _lblServerStatus.ForeColor = Color.ForestGreen;
                UpdateControlsState();
                await _server.StartAsync(port);
            };

            _btnStopServer.Click += (_, _) =>
            {
                _server.Stop();
                UpdateControlsState();
            };

            _server.MessageLogged += msg => RunOnUiThread(() => AppendLine(msg.ToString()));
            _server.ClientListChanged += names => RunOnUiThread(() => RefreshClientList(names));
            _server.ServerStopped += status => RunOnUiThread(() =>
            {
                _lblServerStatus.Text = $"Sunucu Durumu: {status}";
                _lblServerStatus.ForeColor = Color.Firebrick;
                UpdateControlsState();
            });

            _btnConnect.Click += async (_, _) =>
            {
                string host = _txtHost.Text.Trim();
                string username = _txtUsername.Text.Trim();
                int port = (int)_numPort.Value;

                if (string.IsNullOrWhiteSpace(host))
                {
                    MessageBox.Show("Lütfen geçerli bir sunucu adresi (ör. 127.0.0.1) girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (string.IsNullOrWhiteSpace(username))
                {
                    MessageBox.Show("Lütfen bir kullanıcı adı girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _btnConnect.Enabled = false;
                await _client.ConnectAsync(host, port, username);
                UpdateControlsState();
            };

            _btnDisconnect.Click += (_, _) =>
            {
                _client.Disconnect();
                UpdateControlsState();
            };

            _client.MessageReceived += msg => RunOnUiThread(() => AppendLine(msg.ToString()));
            _client.ConnectionStatusChanged += status => RunOnUiThread(() =>
            {
                _lblClientStatus.Text = $"İstemci: {status}";
                _lblClientStatus.ForeColor = _client.IsConnected ? Color.ForestGreen : Color.Firebrick;
                UpdateControlsState();
            });
            _client.ErrorOccurred += err => RunOnUiThread(() =>
            {
                AppendLine($"[{DateTime.Now:HH:mm:ss}] ! Hata: {err}");
                MessageBox.Show(err, "Bağlantı / Ağ Hatası", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            });

            FormClosing += (_, _) =>
            {
                _client.Dispose();
                _server.Dispose();
            };
        }

        private async Task SendCurrentMessageAsync()
        {
            string text = _txtInput.Text.Trim();
            if (string.IsNullOrEmpty(text))
                return;

            if (!_client.IsConnected)
            {
                MessageBox.Show("Mesaj göndermek için önce bir sunucuya bağlanın.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _txtInput.Clear();
            await _client.SendMessageAsync(text);
            _txtInput.Focus();
        }

        private void RefreshClientList(IReadOnlyList<string> names)
        {
            _lstClients.Items.Clear();
            foreach (string name in names)
            {
                _lstClients.Items.Add(name);
            }
        }

        private void AppendLine(string line)
        {
            if (_rtbMessages.TextLength > 0)
            {
                _rtbMessages.AppendText(Environment.NewLine + line);
            }
            else
            {
                _rtbMessages.AppendText(line);
            }
            _rtbMessages.SelectionStart = _rtbMessages.TextLength;
            _rtbMessages.ScrollToCaret();
        }

        private void UpdateControlsState()
        {
            _btnStartServer.Enabled = !_server.IsRunning;
            _btnStopServer.Enabled = _server.IsRunning;
            _numPort.Enabled = !_server.IsRunning;

            _btnConnect.Enabled = !_client.IsConnected;
            _btnDisconnect.Enabled = _client.IsConnected;
            _txtUsername.Enabled = !_client.IsConnected;
            _txtHost.Enabled = !_client.IsConnected;
            _btnSend.Enabled = _client.IsConnected;
        }

        private void RunOnUiThread(Action action)
        {
            if (IsDisposed || Disposing)
                return;

            if (InvokeRequired)
            {
                BeginInvoke(action);
            }
            else
            {
                action();
            }
        }
    }
}