using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Renci.SshNet;
using Renci.SshNet.Common;
using System.Text;

namespace SshClientApp;

public sealed class MainForm : Form
{
    private readonly TextBox _hostTextBox = new();
    private readonly NumericUpDown _portNumeric = new();
    private readonly TextBox _usernameTextBox = new();
    private readonly TextBox _passwordTextBox = new();
    private readonly TextBox _keyPathTextBox = new();
    private readonly TextBox _keyPassphraseTextBox = new();
    private readonly CheckBox _useKeyCheckBox = new();
    private readonly ComboBox _profileComboBox = new();
    private readonly Button _saveProfileButton = new();
    private readonly Button _deleteProfileButton = new();
    private readonly Button _browseKeyButton = new();
    private readonly Button _connectButton = new();
    private readonly Button _disconnectButton = new();
    private readonly RichTextBox _terminalOutput = new();
    private readonly TextBox _commandInput = new();
    private readonly StatusStrip _statusStrip = new();
    private readonly ToolStripStatusLabel _statusLabel = new();

    private SshClient? _sshClient;
    private ShellStream? _shellStream;
    private CancellationTokenSource? _readCts;
    private bool _isConnected;
    private bool _isConnecting;
    private readonly ConnectionProfileStore _profileStore = new();
    private readonly List<ConnectionProfile> _profiles = new();

    public MainForm()
    {
        Text = "SSH Client App";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(980, 700);
        Font = new Font("Segoe UI", 9F);

        InitializeLayout();
        LoadProfiles();
        UpdateUiState(isConnected: false);
    }

    private void InitializeLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(12),
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var connectionGroup = BuildConnectionGroup();
        root.Controls.Add(connectionGroup, 0, 0);

        _terminalOutput.Dock = DockStyle.Fill;
        _terminalOutput.ReadOnly = true;
        _terminalOutput.BackColor = Color.Black;
        _terminalOutput.ForeColor = Color.LightGreen;
        _terminalOutput.Font = new Font("Consolas", 10.5F);
        _terminalOutput.BorderStyle = BorderStyle.FixedSingle;
        _terminalOutput.HideSelection = false;
        _terminalOutput.ScrollBars = RichTextBoxScrollBars.Vertical;
        root.Controls.Add(_terminalOutput, 0, 1);

        var inputPanel = new Panel { Dock = DockStyle.Fill, Height = 44 };
        var inputLabel = new Label
        {
            Text = "Command",
            AutoSize = true,
            Dock = DockStyle.Left,
            Padding = new Padding(0, 12, 8, 0),
        };
        _commandInput.Dock = DockStyle.Fill;
        _commandInput.Font = new Font("Consolas", 10.5F);
        _commandInput.KeyDown += CommandInputOnKeyDown;
        inputPanel.Controls.Add(_commandInput);
        inputPanel.Controls.Add(inputLabel);
        root.Controls.Add(inputPanel, 0, 2);

        _statusStrip.Dock = DockStyle.Bottom;
        _statusStrip.Items.Add(_statusLabel);
        _statusLabel.Text = "Disconnected";

        Controls.Add(root);
        Controls.Add(_statusStrip);
    }

    private GroupBox BuildConnectionGroup()
    {
        var group = new GroupBox
        {
            Text = "Connection",
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(12, 8, 12, 12),
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 6,
            RowCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _hostTextBox.Text = "localhost";
        _portNumeric.Minimum = 1;
        _portNumeric.Maximum = 65535;
        _portNumeric.Value = 22;

        _passwordTextBox.UseSystemPasswordChar = true;
        _keyPassphraseTextBox.UseSystemPasswordChar = true;

        _browseKeyButton.Text = "Browsee";
        _browseKeyButton.AutoSize = false;
        _browseKeyButton.Height = 32;
        _browseKeyButton.Padding = new Padding(10, 0, 10, 0);
        _browseKeyButton.Click += BrowseKeyButtonOnClick;

        _profileComboBox.DropDownStyle = ComboBoxStyle.DropDown;
        _profileComboBox.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        _profileComboBox.AutoCompleteSource = AutoCompleteSource.ListItems;
        _profileComboBox.SelectedIndexChanged += ProfileComboBoxOnSelectedIndexChanged;

        _saveProfileButton.Text = "Save";
        _saveProfileButton.AutoSize = false;
        _saveProfileButton.Size = new Size(80, 32);
        _saveProfileButton.Click += SaveProfileButtonOnClick;

        _deleteProfileButton.Text = "Delete";
        _deleteProfileButton.AutoSize = false;
        _deleteProfileButton.Size = new Size(80, 32);
        _deleteProfileButton.Click += DeleteProfileButtonOnClick;

        _useKeyCheckBox.Text = "Use key authentication";
        _useKeyCheckBox.AutoSize = true;
        _useKeyCheckBox.CheckedChanged += UseKeyCheckBoxOnCheckedChanged;

        _connectButton.Text = "Connect";
        _connectButton.AutoSize = false;
        _connectButton.Size = new Size(110, 32);
        _connectButton.Click += ConnectButtonOnClick;

        _disconnectButton.Text = "Disconnect";
        _disconnectButton.AutoSize = false;
        _disconnectButton.Size = new Size(110, 32);
        _disconnectButton.Click += DisconnectButtonOnClick;

        var profileButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
        };
        profileButtons.Controls.Add(_saveProfileButton);
        profileButtons.Controls.Add(_deleteProfileButton);

        AddLabeledControl(grid, "Profile", _profileComboBox, 0, 0, colSpan: 3);
        grid.Controls.Add(profileButtons, 4, 0);
        grid.SetColumnSpan(profileButtons, 2);

        AddLabeledControl(grid, "Host", _hostTextBox, 0, 1);
        AddLabeledControl(grid, "Port", _portNumeric, 2, 1);
        AddLabeledControl(grid, "User", _usernameTextBox, 4, 1);
        AddLabeledControl(grid, "Password", _passwordTextBox, 0, 2);

        var keyPanel = new Panel { Dock = DockStyle.Fill, Height = 34 };
        _keyPathTextBox.Dock = DockStyle.Fill;
        _browseKeyButton.Dock = DockStyle.Right;
        var browseWidth = TextRenderer.MeasureText(_browseKeyButton.Text, _browseKeyButton.Font).Width + 24;
        _browseKeyButton.Width = Math.Max(90, browseWidth);
        keyPanel.Controls.Add(_keyPathTextBox);
        keyPanel.Controls.Add(_browseKeyButton);

        AddLabeledControl(grid, "Key File", keyPanel, 2, 2, colSpan: 4);
        AddLabeledControl(grid, "Passphrase", _keyPassphraseTextBox, 0, 3);

        grid.Controls.Add(_useKeyCheckBox, 2, 3);
        grid.SetColumnSpan(_useKeyCheckBox, 2);
        _useKeyCheckBox.Anchor = AnchorStyles.Left;

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0, 8, 0, 0),
            Padding = new Padding(0, 0, 0, 4),
        };
        buttonPanel.Controls.Add(_connectButton);
        buttonPanel.Controls.Add(_disconnectButton);

        var contentPanel = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        contentPanel.Controls.Add(buttonPanel);
        contentPanel.Controls.Add(grid);

        group.Controls.Add(contentPanel);
        return group;
    }

    private void AddLabeledControl(TableLayoutPanel grid, string label, Control control, int column, int row, int colSpan = 1)
    {
        var labelControl = new Label
        {
            Text = label,
            TextAlign = ContentAlignment.MiddleLeft,
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 4, 0, 0),
        };
        grid.Controls.Add(labelControl, column, row);
        grid.Controls.Add(control, column + 1, row);
        grid.SetColumnSpan(control, colSpan);
        control.Dock = DockStyle.Fill;
    }

    private void BrowseKeyButtonOnClick(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Private key files|*.ppk;*.pem;*.key|All files|*.*",
            Title = "Select SSH Private Key",
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _keyPathTextBox.Text = dialog.FileName;
        }
    }

    private async void ConnectButtonOnClick(object? sender, EventArgs e)
    {
        try
        {
            UpdateUiState(isConnected: false, isConnecting: true);
            AppendOutput("Connecting...\n");

            var connectionInfo = BuildConnectionInfo();
            _sshClient = new SshClient(connectionInfo);
            await Task.Run(() => _sshClient.Connect());

            _shellStream = _sshClient.CreateShellStream("xterm", 80, 24, 800, 600, 1024);
            _readCts = new CancellationTokenSource();
            _ = Task.Run(() => ReadFromShellAsync(_readCts.Token));

            UpdateUiState(isConnected: true);
            AppendOutput("Connected.\n");
        }
        catch (Exception ex)
        {
            UpdateUiState(isConnected: false);
            AppendOutput($"Connection failed: {ex.Message}\n");
        }
    }

    private void DisconnectButtonOnClick(object? sender, EventArgs e)
    {
        Disconnect();
    }

    private void Disconnect()
    {
        try
        {
            _readCts?.Cancel();
            _shellStream?.Dispose();

            if (_sshClient?.IsConnected == true)
            {
                _sshClient.Disconnect();
            }
            _sshClient?.Dispose();
        }
        catch (Exception ex)
        {
            AppendOutput($"Disconnect error: {ex.Message}\n");
        }
        finally
        {
            _shellStream = null;
            _sshClient = null;
            _readCts = null;
            UpdateUiState(isConnected: false);
            AppendOutput("Disconnected.\n");
        }
    }

    private ConnectionInfo BuildConnectionInfo()
    {
        var host = _hostTextBox.Text.Trim();
        var port = (int)_portNumeric.Value;
        var username = _usernameTextBox.Text.Trim();
        var password = _passwordTextBox.Text;
        var keyPath = _keyPathTextBox.Text.Trim();
        var passphrase = _keyPassphraseTextBox.Text;
        var useKey = _useKeyCheckBox.Checked;

        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException("Host is required.");
        }
        if (string.IsNullOrWhiteSpace(username))
        {
            throw new InvalidOperationException("Username is required.");
        }

        var methods = new List<AuthenticationMethod>();

        if (useKey)
        {
            if (!File.Exists(keyPath))
            {
                throw new FileNotFoundException("Key file not found.", keyPath);
            }
            PrivateKeyFile keyFile = string.IsNullOrWhiteSpace(passphrase)
                ? new PrivateKeyFile(keyPath)
                : new PrivateKeyFile(keyPath, passphrase);
            methods.Add(new PrivateKeyAuthenticationMethod(username, keyFile));
        }

        if (!useKey && !string.IsNullOrWhiteSpace(password))
        {
            methods.Add(new PasswordAuthenticationMethod(username, password));
        }

        if (methods.Count == 0)
        {
            throw new InvalidOperationException(useKey
                ? "Provide a private key."
                : "Provide a password.");
        }

        var connectionInfo = new ConnectionInfo(host, port, username, methods.ToArray());
        connectionInfo.Timeout = TimeSpan.FromSeconds(15);
        return connectionInfo;
    }

    private async Task ReadFromShellAsync(CancellationToken token)
    {
        if (_shellStream == null)
        {
            return;
        }

        var buffer = new byte[4096];
        while (!token.IsCancellationRequested && _sshClient?.IsConnected == true && _shellStream != null)
        {
            try
            {
                var read = await _shellStream.ReadAsync(buffer, 0, buffer.Length, token);
                if (read > 0)
                {
                    var text = Encoding.UTF8.GetString(buffer, 0, read);
                    AppendOutput(text);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                AppendOutput($"Read error: {ex.Message}\n");
                break;
            }
        }
    }

    private void CommandInputOnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter)
        {
            return;
        }

        e.SuppressKeyPress = true;
        var command = _commandInput.Text;
        _commandInput.Clear();

        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        if (_shellStream == null || _sshClient?.IsConnected != true)
        {
            AppendOutput("Not connected.\n");
            return;
        }

        try
        {
            _shellStream.WriteLine(command);
        }
        catch (Exception ex)
        {
            AppendOutput($"Send error: {ex.Message}\n");
        }
    }

    private void AppendOutput(string text)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action<string>(AppendOutput), text);
            return;
        }

        _terminalOutput.AppendText(text);
        _terminalOutput.SelectionStart = _terminalOutput.TextLength;
        _terminalOutput.ScrollToCaret();
    }

    private void UpdateUiState(bool isConnected, bool isConnecting = false)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action<bool, bool>(UpdateUiState), isConnected, isConnecting);
            return;
        }

        _isConnected = isConnected;
        _isConnecting = isConnecting;
        var canEdit = !isConnected && !isConnecting;
        _hostTextBox.Enabled = canEdit;
        _portNumeric.Enabled = canEdit;
        _usernameTextBox.Enabled = canEdit;
        _profileComboBox.Enabled = canEdit;
        _saveProfileButton.Enabled = canEdit;
        _deleteProfileButton.Enabled = canEdit && _profileComboBox.SelectedIndex >= 0;
        _useKeyCheckBox.Enabled = canEdit;

        var useKey = _useKeyCheckBox.Checked;
        _passwordTextBox.Enabled = canEdit && !useKey;
        _keyPathTextBox.Enabled = canEdit && useKey;
        _keyPassphraseTextBox.Enabled = canEdit && useKey;
        _browseKeyButton.Enabled = canEdit && useKey;

        _connectButton.Enabled = canEdit;
        _disconnectButton.Enabled = isConnected;
        _commandInput.Enabled = isConnected;

        if (isConnecting)
        {
            _statusLabel.Text = "Connecting...";
        }
        else
        {
            _statusLabel.Text = isConnected ? "Connected" : "Disconnected";
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        Disconnect();
        base.OnFormClosing(e);
    }

    private void UseKeyCheckBoxOnCheckedChanged(object? sender, EventArgs e)
    {
        UpdateUiState(_isConnected, _isConnecting);
    }

    private void LoadProfiles()
    {
        _profiles.Clear();
        _profiles.AddRange(_profileStore.Load());

        _profileComboBox.BeginUpdate();
        _profileComboBox.Items.Clear();
        foreach (var profile in _profiles)
        {
            _profileComboBox.Items.Add(profile.Name);
        }
        _profileComboBox.EndUpdate();
    }

    private void ProfileComboBoxOnSelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_profileComboBox.SelectedIndex < 0)
        {
            _deleteProfileButton.Enabled = false;
            return;
        }

        var profile = _profiles[_profileComboBox.SelectedIndex];
        ApplyProfile(profile);
        _deleteProfileButton.Enabled = true;
    }

    private void ApplyProfile(ConnectionProfile profile)
    {
        _hostTextBox.Text = profile.Host;
        _portNumeric.Value = profile.Port;
        _usernameTextBox.Text = profile.Username;
        _useKeyCheckBox.Checked = profile.UseKey;
        _keyPathTextBox.Text = profile.KeyPath ?? string.Empty;
        _keyPassphraseTextBox.Text = _profileStore.Unprotect(profile.KeyPassphraseProtected);
        _passwordTextBox.Text = _profileStore.Unprotect(profile.PasswordProtected);
        UpdateUiState(_isConnected, _isConnecting);
    }

    private void SaveProfileButtonOnClick(object? sender, EventArgs e)
    {
        var name = _profileComboBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show(this, "Profile name is required.", "Profile", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var existingIndex = _profiles.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        var profile = BuildProfile(name);

        if (existingIndex >= 0)
        {
            _profiles[existingIndex] = profile;
        }
        else
        {
            _profiles.Add(profile);
        }

        _profileStore.Save(_profiles);
        LoadProfiles();
        _profileComboBox.SelectedIndex = _profiles.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private void DeleteProfileButtonOnClick(object? sender, EventArgs e)
    {
        if (_profileComboBox.SelectedIndex < 0)
        {
            return;
        }

        var name = _profileComboBox.SelectedItem?.ToString() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var confirm = MessageBox.Show(this, $"Delete profile '{name}'?", "Profile", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes)
        {
            return;
        }

        _profiles.RemoveAll(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        _profileStore.Save(_profiles);
        LoadProfiles();
        _profileComboBox.Text = string.Empty;
        _deleteProfileButton.Enabled = false;
    }

    private ConnectionProfile BuildProfile(string name)
    {
        return new ConnectionProfile
        {
            Name = name,
            Host = _hostTextBox.Text.Trim(),
            Port = (int)_portNumeric.Value,
            Username = _usernameTextBox.Text.Trim(),
            UseKey = _useKeyCheckBox.Checked,
            KeyPath = _keyPathTextBox.Text.Trim(),
            PasswordProtected = _profileStore.Protect(_passwordTextBox.Text),
            KeyPassphraseProtected = _profileStore.Protect(_keyPassphraseTextBox.Text),
        };
    }
}
