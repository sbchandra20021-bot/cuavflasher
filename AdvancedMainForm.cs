using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CUAVFlasher
{
    public class AdvancedMainForm : Form
    {
        private const string CLI_PATH = @"C:\Program Files\STMicroelectronics\STM32Cube\STM32CubeProgrammer\bin\STM32_Programmer_CLI.exe";
        private const string DefaultAddress = "0x08000000";
        private readonly string passwordFile;
        private DataGridView dgvFiles;
        private Button btnAddFile, btnRemoveSelected, btnUploadAll;
        private Button btnHamburger;
        private Button btnConnect;
        private Panel pnlConnectionIndicator;
        private Label lblConnectionText;
        private bool isDarkTheme = true;
        private Color darkBack = Color.FromArgb(28, 32, 38);
        private Color darkPanel = Color.FromArgb(36, 41, 51);
        private Color darkAccent = Color.FromArgb(32, 185, 255);
        private Color darkGrid = Color.FromArgb(44, 48, 58);
        private Color darkText = Color.FromArgb(220, 230, 245);
        private Color darkSubtle = Color.FromArgb(120, 140, 160);
        private Color lightBack = Color.FromArgb(245, 247, 250);
        private Color lightPanel = Color.FromArgb(230, 235, 245);
        private Color lightAccent = Color.FromArgb(0, 120, 215);
        private Color lightGrid = Color.FromArgb(210, 220, 230);
        private Color lightText = Color.FromArgb(30, 35, 45);
        private Color lightSubtle = Color.FromArgb(100, 110, 130);
        private TextBox txtLog;
        private Panel storagePanel;
        private ProgressBar progressBar;
        private Label lblProgressInfo;
        private OpenFileDialog openFileDialog;
        private StorageVisualizerControl storageVisualizer;
        private Label storageLabel;
        private Label storageInfo;
        private long deviceFlashSize = 1024 * 1024; // Default 1MB, will update after connect
        private const uint chunkSize = 0x00020000;

        public AdvancedMainForm()
        {
            passwordFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "password.dat");
            InitializeComponents();
            EnsureDefaultPassword();
        }

        private void InitializeComponents()
        {
            Text = "TARA-UAV Firmware Uploader";
            ClientSize = new Size(1200, 750);
            Font = new Font("Segoe UI", 9F);
            this.BackColor = darkBack;
            this.Padding = new Padding(10);

            // Header
            var lblTitle = new Label
            {
                Text = "TARA-UAV Firmware Uploader",
                Font = new Font("Segoe UI Semibold", 20F, FontStyle.Bold),
                ForeColor = darkAccent,
                Location = new Point(20, 12),
                AutoSize = true,
                Name = "lblTitle"
            };
            Controls.Add(lblTitle);

            var lblSub = new Label
            {
                Text = "CUAV X7 Multi-Image Flasher",
                Font = new Font("Segoe UI", 9F),
                ForeColor = darkSubtle,
                Location = new Point(24, 46),
                AutoSize = true,
                Name = "lblSub"
            };
            Controls.Add(lblSub);

            // Connection controls
            btnConnect = new Button { Text = "Connect", Location = new Point(920, 12), Size = new Size(100, 32), Anchor = AnchorStyles.Top | AnchorStyles.Right, FlatStyle = FlatStyle.Flat, BackColor = darkPanel, ForeColor = darkAccent };
            btnConnect.Click += BtnConnect_Click;
            Controls.Add(btnConnect);

            pnlConnectionIndicator = new Panel { Size = new Size(16, 16), Location = new Point(1030, 18), BackColor = Color.DarkRed, Anchor = AnchorStyles.Top | AnchorStyles.Right, BorderStyle = BorderStyle.FixedSingle };
            Controls.Add(pnlConnectionIndicator);

            lblConnectionText = new Label { Text = "Disconnected", ForeColor = darkText, Location = new Point(1055, 16), AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            Controls.Add(lblConnectionText);

            // More menu button
            btnHamburger = new Button
            {
                Text = "☰",
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                Size = new Size(40, 32),
                Location = new Point(ClientSize.Width - 50, 12),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = darkPanel,
                ForeColor = darkAccent
            };
            btnHamburger.Click += (s, e) =>
            {
                var menu = new ContextMenuStrip();
                menu.Items.Add("Save Session").Click += (s2, e2) => BtnSaveSession_Click(s2, e2);
                menu.Items.Add("Load Session").Click += (s2, e2) => BtnLoadSession_Click(s2, e2);
                menu.Items.Add("Change Password").Click += (s2, e2) => BtnChangePassword_Click(s2, e2);
                menu.Items.Add("Toggle Theme").Click += (s2, e2) => BtnToggleTheme_Click(s2, e2);
                menu.Items.Add("Clear Logs").Click += (s2, e2) => txtLog.Clear();
                menu.Show(btnHamburger, new Point(0, btnHamburger.Height));
            };
            Controls.Add(btnHamburger);

            // DataGridView for files
            dgvFiles = new DataGridView
            {
                Location = new Point(20, 92),
                Size = new Size(640, 350),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect
            };

            dgvFiles.Columns.Add(new DataGridViewTextBoxColumn { Name = "FileName", HeaderText = "File Name", ReadOnly = true });
            dgvFiles.Columns.Add(new DataGridViewTextBoxColumn { Name = "Address", HeaderText = "Address", Width = 120 });
            dgvFiles.Columns.Add(new DataGridViewTextBoxColumn { Name = "Size", HeaderText = "Size (bytes)", ReadOnly = true, Width = 120 });
            dgvFiles.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", ReadOnly = true, Width = 120 });
            dgvFiles.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColorTag", HeaderText = "ColorTag", ReadOnly = true, Visible = false });
            dgvFiles.Columns.Add(new DataGridViewTextBoxColumn { Name = "FullPath", HeaderText = "FullPath", ReadOnly = true, Visible = false });

            Controls.Add(dgvFiles);

            // Action buttons
            btnAddFile = new Button { Text = "Add Files", Location = new Point(20, 460), Size = new Size(100, 32), Anchor = AnchorStyles.Bottom | AnchorStyles.Left, FlatStyle = FlatStyle.Flat, BackColor = darkPanel, ForeColor = darkAccent };
            btnRemoveSelected = new Button { Text = "Remove", Location = new Point(130, 460), Size = new Size(100, 32), Anchor = AnchorStyles.Bottom | AnchorStyles.Left, FlatStyle = FlatStyle.Flat, BackColor = darkPanel, ForeColor = darkAccent };
            btnUploadAll = new Button { Text = "Upload All", Location = new Point(240, 460), Size = new Size(100, 32), Anchor = AnchorStyles.Bottom | AnchorStyles.Left, FlatStyle = FlatStyle.Flat, BackColor = darkPanel, ForeColor = darkAccent };
            btnAddFile.Click += BtnAddFile_Click;
            btnRemoveSelected.Click += BtnRemoveSelected_Click;
            btnUploadAll.Click += BtnUploadAll_Click;
            Controls.AddRange(new Control[] { btnAddFile, btnRemoveSelected, btnUploadAll });

            // Right panel for progress and logs
            progressBar = new ProgressBar { Location = new Point(680, 92), Size = new Size(500, 20), Anchor = AnchorStyles.Top | AnchorStyles.Right, BackColor = darkPanel, ForeColor = darkAccent };
            Controls.Add(progressBar);

            lblProgressInfo = new Label { Text = "Idle", Location = new Point(680, 120), ForeColor = darkAccent, AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            Controls.Add(lblProgressInfo);

            txtLog = new TextBox { Location = new Point(680, 145), Size = new Size(500, 315), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Anchor = AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom, BackColor = darkPanel, ForeColor = darkText, BorderStyle = BorderStyle.FixedSingle };
            Controls.Add(txtLog);

            openFileDialog = new OpenFileDialog { Multiselect = true, Filter = "Binary Files (*.bin;*.hex)|*.bin;*.hex|All Files (*.*)|*.*" };

            dgvFiles.CellEndEdit += DgvFiles_CellEndEdit;
            dgvFiles.AllowDrop = true;
            dgvFiles.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            dgvFiles.DragDrop += (s, e) => { var files = (string[])e.Data.GetData(DataFormats.FileDrop); AddFiles(files); };

            ApplyThemeDefaults();
            InitializeStorageIndicator();
            UpdateStorageIndicator();
        }

        private void ApplyThemeDefaults()
        {
            var buttonList = new[] { btnAddFile, btnRemoveSelected, btnUploadAll, btnConnect, btnHamburger };

            foreach (var btn in buttonList)
            {
                if (btn == null) continue;

                btn.BackColor = isDarkTheme ? darkPanel : lightPanel;
                btn.ForeColor = isDarkTheme ? darkAccent : lightAccent;
                btn.FlatStyle = FlatStyle.Flat;
            }
            dgvFiles.EnableHeadersVisualStyles = false;
            if (isDarkTheme)
            {
                dgvFiles.BackgroundColor = darkBack;
                dgvFiles.ColumnHeadersDefaultCellStyle.BackColor = darkPanel;
                dgvFiles.ColumnHeadersDefaultCellStyle.ForeColor = darkAccent;
                dgvFiles.RowsDefaultCellStyle.BackColor = darkBack;
                dgvFiles.RowsDefaultCellStyle.ForeColor = darkText;
                dgvFiles.RowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(50, 95, 120);
                dgvFiles.RowsDefaultCellStyle.SelectionForeColor = darkAccent;
                dgvFiles.GridColor = darkGrid;
                txtLog.BackColor = darkPanel;
                txtLog.ForeColor = darkText;
                lblConnectionText.ForeColor = darkText;
                lblProgressInfo.ForeColor = darkAccent;
                var lblTitle = Controls.Find("lblTitle", true).FirstOrDefault() as Label;
                if (lblTitle != null) lblTitle.ForeColor = darkAccent;
                var lblSub = Controls.Find("lblSub", true).FirstOrDefault() as Label;
                if (lblSub != null) lblSub.ForeColor = darkSubtle;
            }
            else
            {
                // Aesthetic light theme: soft blue/gray, not full white
                Color softBack = Color.FromArgb(238, 243, 250);
                Color softPanel = Color.FromArgb(220, 230, 245);
                Color softAccent = Color.FromArgb(60, 140, 220);
                Color softGrid = Color.FromArgb(200, 210, 230);
                Color softText = Color.FromArgb(40, 50, 70);
                Color softSubtle = Color.FromArgb(120, 130, 160);
                dgvFiles.BackgroundColor = softBack;
                dgvFiles.ColumnHeadersDefaultCellStyle.BackColor = softPanel;
                dgvFiles.ColumnHeadersDefaultCellStyle.ForeColor = softAccent;
                dgvFiles.RowsDefaultCellStyle.BackColor = softBack;
                dgvFiles.RowsDefaultCellStyle.ForeColor = softText;
                dgvFiles.RowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(210, 230, 255);
                dgvFiles.RowsDefaultCellStyle.SelectionForeColor = softAccent;
                dgvFiles.GridColor = softGrid;
                txtLog.BackColor = softPanel;
                txtLog.ForeColor = softText;
                lblConnectionText.ForeColor = softText;
                lblProgressInfo.ForeColor = softAccent;
                var lblTitle = Controls.Find("lblTitle", true).FirstOrDefault() as Label;
                if (lblTitle != null) lblTitle.ForeColor = softAccent;
                var lblSub = Controls.Find("lblSub", true).FirstOrDefault() as Label;
                if (lblSub != null) lblSub.ForeColor = softSubtle;
            }
            dgvFiles.BorderStyle = BorderStyle.None;
            dgvFiles.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgvFiles.ColumnHeadersHeight = 30;
        }

        private async void BtnConnect_Click(object sender, EventArgs e)
        {
            await DetectStLinkAsync();
        }

        private async Task DetectStLinkAsync()
        {
            SetConnectionState(false, "Scanning...");
            AppendLog("Running STM32_Programmer_CLI -l to detect ST-LINK...");
            if (!File.Exists(CLI_PATH)) { AppendLog($"CLI not found at {CLI_PATH}"); SetConnectionState(false, "CLI Not Found"); return; }

            var psi = new ProcessStartInfo { FileName = CLI_PATH, Arguments = "-l", CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            try
            {
                using (var proc = Process.Start(psi))
                {
                    var output = await proc.StandardOutput.ReadToEndAsync();
                    var err = await proc.StandardError.ReadToEndAsync();
                    proc.WaitForExit();
                    AppendCliOutput(output);
                    if (!string.IsNullOrEmpty(err)) AppendCliOutput("[ERR] " + err);

                    bool connected = false;

                    if (proc.ExitCode == 0)
                    {
                        if (Regex.IsMatch(output, @"ST-LINK\s+SN\s*:", RegexOptions.IgnoreCase))
                        {
                            connected = true;
                        }
                        else if (output.IndexOf("No ST-LINK detected", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            connected = false;
                        }
                    }
                    else if (output.IndexOf("No ST-LINK detected", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             output.IndexOf("No STLink detected", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        connected = false;
                        AppendLog("No ST-LINK detected. Please check connection and drivers.");
                    }
                    else if (!string.IsNullOrEmpty(err))
                    {
                        connected = false;
                        AppendLog("Error from CLI: " + err);
                    }
                    SetConnectionState(connected, connected ? "Connected" : "Disconnected");
                }
            }
            catch (Exception ex) { AppendLog("Error during detection: " + ex.Message); SetConnectionState(false, "Error"); }
            //UpdateStorageIndicator();

        }

        private void SetConnectionState(bool connected, string text)
        {
            if (InvokeRequired) { BeginInvoke(new Action(() => SetConnectionState(connected, text))); return; }
            pnlConnectionIndicator.BackColor = connected ? Color.LimeGreen : Color.DarkRed;
            lblConnectionText.Text = text;
            btnUploadAll.Enabled = connected;
            btnConnect.Text = connected ? "Connected" : "Connect";
        }

        private void BtnToggleTheme_Click(object sender, EventArgs e)
        {
            isDarkTheme = !isDarkTheme;
            if (isDarkTheme)
            {
                this.BackColor = Color.FromArgb(19, 21, 28);
            }
            else
            {
                this.BackColor = Color.WhiteSmoke;
            }
            ApplyThemeDefaults();
            UpdateStorageTheme();
        }

        private void UpdateStorageTheme()
        {
            if (storagePanel != null)
            {
                storagePanel.BackColor = isDarkTheme ? darkPanel : lightPanel;
                storageLabel.ForeColor = isDarkTheme ? darkText : lightText;
                storageInfo.ForeColor = isDarkTheme ? darkSubtle : lightSubtle;
            }

            if (storageVisualizer != null)
            {
                storageVisualizer.BackColor = isDarkTheme ? darkBack : Color.FromArgb(250, 252, 255);
                storageVisualizer.ThemeIsDark = isDarkTheme;
                storageVisualizer.Invalidate();
            }
        }

        private void BtnAddFile_Click(object sender, EventArgs e)
        {
            if (openFileDialog.ShowDialog(this) != DialogResult.OK) return;
            AddFiles(openFileDialog.FileNames);
        }

        private void AddFiles(IEnumerable<string> files)
        {
            int existing = dgvFiles.Rows.Count;
            foreach (var file in files)
            {
                if (!File.Exists(file)) { AppendLog($"File not found: {file}"); continue; }
                var fi = new FileInfo(file);
                var rowIndex = dgvFiles.Rows.Add();
                var row = dgvFiles.Rows[rowIndex];
                row.Cells["FileName"].Value = Path.GetFileName(file);
                row.Cells["FullPath"].Value = file;
                uint addr = 0;
                try { addr = unchecked((uint)(Convert.ToUInt32(DefaultAddress.Substring(2), 16) + existing * chunkSize)); }
                catch { addr = 0x08000000; }
                row.Cells["Address"].Value = $"0x{addr:X8}";
                existing++;
                row.Cells["Size"].Value = fi.Length.ToString();
                row.Cells["Status"].Value = "Pending";
                var color = ColorFromHsl(200 + (rowIndex * 10) % 60, 60, 55);
                row.Cells["ColorTag"].Value = color.ToArgb().ToString();
                row.DefaultCellStyle.BackColor = Color.FromArgb(28, 28, 36);
                row.DefaultCellStyle.ForeColor = Color.White;
            }
            dgvFiles.Invalidate();
            UpdateStorageIndicator();
        }

        private void BtnRemoveSelected_Click(object sender, EventArgs e)
        {
            if (dgvFiles.SelectedRows.Count == 0) return;
            var rows = dgvFiles.SelectedRows.Cast<DataGridViewRow>().ToList();
            foreach (var r in rows) dgvFiles.Rows.Remove(r);
            UpdateStorageIndicator();
        }

        private void DgvFiles_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && dgvFiles.Columns[e.ColumnIndex].Name == "Address")
            {
                var val = (dgvFiles.Rows[e.RowIndex].Cells[e.ColumnIndex].Value ?? string.Empty).ToString().Trim();
                if (string.IsNullOrEmpty(val)) dgvFiles.Rows[e.RowIndex].Cells[e.ColumnIndex].Value = DefaultAddress;
            }
        }

        private async void BtnUploadAll_Click(object sender, EventArgs e)
        {
            if (!PromptForPassword()) return;
            if (!File.Exists(CLI_PATH)) { MessageBox.Show(this, "STM32 CLI not found. Update CLI_PATH.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }

            var rows = dgvFiles.Rows.Cast<DataGridViewRow>().ToList();
            var pending = new List<DataGridViewRow>();
            foreach (var r in rows)
            {
                var fileName = r.Cells["FileName"].Value?.ToString() ?? string.Empty;
                var address = r.Cells["Address"].Value?.ToString() ?? DefaultAddress;
                var fullPath = r.Cells["FullPath"].Value?.ToString();
                if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
                {
                    fullPath = FindFullPathForFile(fileName);
                    if (!string.IsNullOrEmpty(fullPath)) r.Cells["FullPath"].Value = fullPath;
                }

                if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath)) { r.Cells["Status"].Value = "Missing"; AppendLog($"File missing: {fileName}"); continue; }
                if (!Regex.IsMatch(address, "^0x[0-9A-Fa-f]+$")) { r.Cells["Status"].Value = "Invalid Address"; AppendLog($"Invalid address for {fileName}: {address}"); continue; }
                pending.Add(r);
            }

            if (pending.Count == 0) { MessageBox.Show(this, "No valid pending files.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            DisableControlsDuringFlash(true);
            progressBar.Minimum = 0; progressBar.Maximum = pending.Count; progressBar.Value = 0; lblProgressInfo.Text = "Starting...";
            int completed = 0; int successCount = 0;
            foreach (var r in pending)
            {
                var fileName = r.Cells["FileName"].Value.ToString();
                var addr = r.Cells["Address"].Value.ToString();
                var fullPath = r.Cells["FullPath"].Value?.ToString();
                r.Cells["Status"].Value = "Flashing";
                lblProgressInfo.Text = $"Flashing {fileName} ({completed + 1}/{pending.Count})";
                try
                {
                    var ok = await FlashFileAsync(fullPath, addr);
                    r.Cells["Status"].Value = ok ? "Success" : "Failed";
                    if (ok) successCount++;
                }
                catch (Exception ex) { r.Cells["Status"].Value = "Failed"; AppendLog($"Error: {ex.Message}"); }
                completed++; progressBar.Value = completed;
            }
            DisableControlsDuringFlash(false);
            lblProgressInfo.Text = successCount == pending.Count ? "SUCCESS" : (successCount == 0 ? "FAILED" : "PARTIAL FAILURE");
            AppendLog($"Flashing complete. Success: {successCount}, Total: {pending.Count}");
            MessageBox.Show(this, lblProgressInfo.Text, "Flash Result", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void DisableControlsDuringFlash(bool disable)
        {
            btnUploadAll.Enabled = !disable;
            btnAddFile.Enabled = !disable;
            btnRemoveSelected.Enabled = !disable;
        }

        private string FindFullPathForFile(string fileName)
        {
            var candidates = Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory, fileName, SearchOption.AllDirectories);
            return candidates.FirstOrDefault();
        }

        private async Task<bool> FlashFileAsync(string filePath, string address)
        {
            string args = $"-c port=SWD -d \"{filePath}\" {address} -v";
            AppendLog($"{DateTime.Now:HH:mm:ss} Executing: {CLI_PATH} {args}");
            var psi = new ProcessStartInfo { FileName = CLI_PATH, Arguments = args, CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var proc = new Process { StartInfo = psi, EnableRaisingEvents = true })
            {
                var tcs = new TaskCompletionSource<int>();
                proc.OutputDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) AppendCliOutput(e.Data); };
                proc.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) AppendCliOutput("[ERR] " + e.Data); };
                proc.Exited += (s, e) => { try { tcs.TrySetResult(proc.ExitCode); } catch (Exception ex) { tcs.TrySetException(ex); } };
                try
                {
                    if (!proc.Start()) { AppendLog("Failed to start CLI."); return false; }
                    proc.BeginOutputReadLine(); proc.BeginErrorReadLine();
                    var exit = await tcs.Task.ConfigureAwait(false);
                    AppendLog($"Process exited with code {exit}");
                    return exit == 0;
                }
                catch (Exception ex) { AppendLog("Process error: " + ex.Message); return false; }
            }
        }

        private void AppendCliOutput(string output) { AppendLog("[CLI] " + output); }
        private void AppendLog(string text) { if (InvokeRequired) { BeginInvoke(new Action(() => AppendLog(text))); return; } txtLog.AppendText($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {text}{Environment.NewLine}"); }

        #region Sessions
        [DataContract]
        class SessionEntry { [DataMember] public string FileName; [DataMember] public string Address; [DataMember] public string ColorArgb; [DataMember] public long Size; [DataMember] public string FullPath; }

        private void BtnSaveSession_Click(object sender, EventArgs e)
        {
            var sfd = new SaveFileDialog { Filter = "Session Files (*.json)|*.json", FileName = "session.json" };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;
            var list = new List<SessionEntry>();
            foreach (DataGridViewRow r in dgvFiles.Rows)
            {
                var full = r.Cells["FullPath"].Value != null ? r.Cells["FullPath"].Value.ToString() : string.Empty;
                list.Add(new SessionEntry { FileName = r.Cells["FileName"].Value.ToString(), Address = r.Cells["Address"].Value.ToString(), ColorArgb = r.Cells["ColorTag"].Value.ToString(), Size = long.Parse(r.Cells["Size"].Value.ToString()), FullPath = full });
            }
            using (var fs = File.Create(sfd.FileName)) new DataContractJsonSerializer(list.GetType()).WriteObject(fs, list);
            AppendLog("Session saved: " + sfd.FileName);
        }

        private void BtnLoadSession_Click(object sender, EventArgs e)
        {
            var ofd = new OpenFileDialog { Filter = "Session Files (*.json)|*.json" };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                using (var fs = File.OpenRead(ofd.FileName))
                {
                    var ser = new DataContractJsonSerializer(typeof(List<SessionEntry>));
                    var list = (List<SessionEntry>)ser.ReadObject(fs);
                    dgvFiles.Rows.Clear();
                    foreach (var s in list)
                    {
                        var idx = dgvFiles.Rows.Add();
                        var r = dgvFiles.Rows[idx];
                        r.Cells["FileName"].Value = s.FileName;
                        r.Cells["Address"].Value = s.Address;
                        r.Cells["Size"].Value = s.Size.ToString();
                        r.Cells["Status"].Value = "Pending";
                        r.Cells["ColorTag"].Value = s.ColorArgb;
                        r.Cells["FullPath"].Value = s.FullPath;
                        r.DefaultCellStyle.BackColor = Color.FromArgb(28, 28, 36);
                        r.DefaultCellStyle.ForeColor = Color.White;
                    }
                    dgvFiles.Invalidate();
                    AppendLog("Session loaded.");
                }
            }
            catch (Exception ex) { AppendLog("Failed to load session: " + ex.Message); }
            // REMOVE THIS
            UpdateStorageIndicator();
        }

        #endregion

        #region Password
        private void EnsureDefaultPassword()
        {
            if (!File.Exists(passwordFile))
            {
                SavePasswordHash("12345");
                AppendLog("Default password initialized.");
            }
        }

        private void SavePasswordHash(string password)
        {
            var salt = new byte[16]; new RNGCryptoServiceProvider().GetBytes(salt);
            var hash = HashPassword(password, salt);
            var payload = Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(hash);
            File.WriteAllText(passwordFile, payload);
        }

        private bool VerifyPassword(string password)
        {
            try
            {
                var data = File.ReadAllText(passwordFile);
                var parts = data.Split(':');
                var salt = Convert.FromBase64String(parts[0]);
                var stored = Convert.FromBase64String(parts[1]);
                var hash = HashPassword(password, salt);
                return stored.SequenceEqual(hash);
            }
            catch { return false; }
        }

        private byte[] HashPassword(string password, byte[] salt)
        {
            using (var sha = SHA256.Create())
            {
                var plain = Encoding.UTF8.GetBytes(password);
                var buf = new byte[salt.Length + plain.Length];
                Buffer.BlockCopy(salt, 0, buf, 0, salt.Length);
                Buffer.BlockCopy(plain, 0, buf, salt.Length, plain.Length);
                return sha.ComputeHash(buf);
            }
        }

        private bool PromptForPassword()
        {
            using (var dlg = new PasswordPrompt())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return false;
                return VerifyPassword(dlg.Password);
            }
        }

        #endregion

        private Color ColorFromHsl(int h, int s, int l)
        {
            double H = h / 360.0, S = s / 100.0, L = l / 100.0;
            double r = 0, g = 0, b = 0;
            if (S == 0) r = g = b = L;
            else
            {
                Func<double, double, double, double> HueToRgb = (pp, qq, tt) =>
                {
                    if (tt < 0) tt += 1;
                    if (tt > 1) tt -= 1;
                    if (tt < 1.0 / 6) return pp + (qq - pp) * 6 * tt;
                    if (tt < 1.0 / 2) return qq;
                    if (tt < 2.0 / 3) return pp + (qq - pp) * (2.0 / 3 - tt) * 6;
                    return pp;
                };
                double q = L < 0.5 ? L * (1 + S) : L + S - L * S;
                double p = 2 * L - q;
                r = HueToRgb(p, q, H + 1.0 / 3);
                g = HueToRgb(p, q, H);
                b = HueToRgb(p, q, H - 1.0 / 3);
            }
            return Color.FromArgb((int)(r * 255), (int)(g * 255), (int)(b * 255));
        }

        private void InitializeStorageIndicator()
        {
            storagePanel = new Panel
            {
                Location = new Point(20, 500),
                Size = new Size(640, 160),
                BackColor = isDarkTheme ? darkPanel : lightPanel,
                BorderStyle = BorderStyle.FixedSingle,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            storageLabel = new Label
            {
                Text = "Storage Usage & Address Mapping:",
                Location = new Point(10, 10),
                AutoSize = true,
                ForeColor = isDarkTheme ? darkText : lightText,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            storagePanel.Controls.Add(storageLabel);

            storageVisualizer = new StorageVisualizerControl
            {
                Location = new Point(10, 35),
                Size = new Size(620, 80),
                BackColor = isDarkTheme ? darkBack : Color.FromArgb(250, 252, 255),
                ThemeIsDark = isDarkTheme,
                DarkThemeColors = new[] { darkBack, darkText },
                LightThemeColors = new[] { Color.FromArgb(250, 252, 255), lightText }
            };
            storagePanel.Controls.Add(storageVisualizer);

            storageInfo = new Label
            {
                Location = new Point(10, 120),
                AutoSize = true,
                ForeColor = isDarkTheme ? darkSubtle : lightSubtle,
                Font = new Font("Segoe UI", 8F)
            };
            storagePanel.Controls.Add(storageInfo);

            Controls.Add(storagePanel);
        }

        private void UpdateStorageIndicator()
        {
            var fileSegments = new List<StorageSegment>();
            long totalSize = 0;

            foreach (DataGridViewRow row in dgvFiles.Rows)
            {
                if (row.Cells["Size"].Value != null &&
                    long.TryParse(row.Cells["Size"].Value.ToString(), out var sz) &&
                    row.Cells["Address"].Value != null &&
                    row.Cells["FileName"].Value != null)
                {
                    var addressStr = row.Cells["Address"].Value.ToString();
                    var fileName = row.Cells["FileName"].Value.ToString();
                    var colorArgb = row.Cells["ColorTag"].Value?.ToString();

                    Color segmentColor = Color.CornflowerBlue;
                    if (!string.IsNullOrEmpty(colorArgb) && int.TryParse(colorArgb, out var argb))
                    {
                        segmentColor = Color.FromArgb(argb);
                    }

                    // Parse hex address
                    uint addressStart = 0;
                    if (!string.IsNullOrEmpty(addressStr) && addressStr.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    {
                        if (uint.TryParse(addressStr.Substring(2), System.Globalization.NumberStyles.HexNumber, null, out var parsedAddr))
                        {
                            addressStart = parsedAddr;
                        }
                    }

                    uint addressEnd = addressStart + (uint)sz;

                    fileSegments.Add(new StorageSegment
                    {
                        FileName = fileName,
                        Size = sz,
                        AddressStart = addressStart,
                        AddressEnd = addressEnd,
                        Color = segmentColor
                    });

                    totalSize += sz;
                }
            }

            long maxSize = deviceFlashSize > 0 ? deviceFlashSize : 1024 * 1024;

            if (storageVisualizer != null)
            {
                storageVisualizer.SetSegments(fileSegments, maxSize);
                storageVisualizer.Invalidate();
            }

            storageInfo.Text = $"Total: {totalSize:N0} / {maxSize:N0} bytes ({(totalSize * 100 / maxSize)}%)";
        }

        private void BtnChangePassword_Click(object sender, EventArgs e)
        {
            using (var dlg = new ChangePasswordPrompt())
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    if (!VerifyPassword(dlg.CurrentPassword))
                    {
                        MessageBox.Show(this, "Current password is incorrect.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    if (string.IsNullOrWhiteSpace(dlg.NewPassword))
                    {
                        MessageBox.Show(this, "New password cannot be empty.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    SavePasswordHash(dlg.NewPassword);
                    AppendLog("Password changed.");
                    MessageBox.Show(this, "Password changed successfully.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }
    }

    public class ChangePasswordPrompt : Form
    {
        public string CurrentPassword => txtCurrent.Text;
        public string NewPassword => txtNew.Text;

        private TextBox txtCurrent;
        private TextBox txtNew;

        public ChangePasswordPrompt()
        {
            Text = "Change Password";
            Size = new Size(380, 200);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;

            var lblCurrent = new Label { Text = "Current Password:", Location = new Point(10, 15), AutoSize = true };
            txtCurrent = new TextBox { Location = new Point(10, 35), Width = 340, UseSystemPasswordChar = true };

            var lblNew = new Label { Text = "New Password:", Location = new Point(10, 70), AutoSize = true };
            txtNew = new TextBox { Location = new Point(10, 90), Width = 340, UseSystemPasswordChar = true };

            var btnOk = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(180, 130) };
            var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(270, 130) };

            Controls.AddRange(new Control[] { lblCurrent, txtCurrent, lblNew, txtNew, btnOk, btnCancel });

            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }
    }

    public class PasswordPrompt : Form
    {
        public string Password => txtPass.Text;
        private TextBox txtPass;

        public PasswordPrompt()
        {
            Text = "Enter Password";
            Size = new Size(360, 140);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            var lbl = new Label { Text = "Password:", Location = new Point(10, 10), AutoSize = true };
            txtPass = new TextBox { Location = new Point(10, 30), Width = 320, UseSystemPasswordChar = true };
            var btnOk = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(170, 60) };
            var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(250, 60) };
            Controls.AddRange(new Control[] { lbl, txtPass, btnOk, btnCancel });
            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }
    }

    public class StorageSegment
    {
        public string FileName { get; set; }
        public long Size { get; set; }
        public uint AddressStart { get; set; }
        public uint AddressEnd { get; set; }
        public Color Color { get; set; }
    }

    public class StorageVisualizerControl : Control
    {
        private List<StorageSegment> segments = new List<StorageSegment>();
        private long maxSize = 1024 * 1024;
        public bool ThemeIsDark { get; set; } = true;
        public Color[] DarkThemeColors { get; set; }
        public Color[] LightThemeColors { get; set; }

        public StorageVisualizerControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
        }

        public void SetSegments(List<StorageSegment> newSegments, long newMaxSize)
        {
            segments = newSegments ?? new List<StorageSegment>();
            maxSize = newMaxSize > 0 ? newMaxSize : 1024 * 1024;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);

            if (segments.Count == 0)
            {
                DrawEmptyState(e);
                return;
            }

            DrawStorageBar(e);
            DrawLegend(e);
        }

        private void DrawStorageBar(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int barX = 5;
            int barY = 5;
            int barWidth = Width - 10;
            int barHeight = 20;

            g.FillRectangle(new SolidBrush(Color.FromArgb(50, 50, 50)), barX, barY, barWidth, barHeight);
            g.DrawRectangle(new Pen(ThemeIsDark ? Color.FromArgb(100, 100, 100) : Color.FromArgb(200, 200, 200)), barX, barY, barWidth, barHeight);

            if (segments.Count == 0)
            {
                return;
            }

            // Draw address labels on top
            var font = new Font("Segoe UI", 7F);
            var labelColor = ThemeIsDark ? Color.FromArgb(180, 180, 180) : Color.FromArgb(80, 80, 80);

            // Find the actual address range from all segments
            uint minAddress = uint.MaxValue;
            uint maxAddress = 0;

            foreach (var segment in segments)
            {
                if (segment.AddressStart < minAddress)
                    minAddress = segment.AddressStart;
                if (segment.AddressEnd > maxAddress)
                    maxAddress = segment.AddressEnd;
            }

            // Use device flash size if it encompasses more than the files
            if ((uint)maxSize > maxAddress)
                maxAddress = (uint)maxSize;
            if (minAddress == uint.MaxValue)
                minAddress = 0;

            uint addressRange = maxAddress - minAddress;
            if (addressRange == 0) addressRange = 1;

            // Start address label
            g.DrawString($"0x{minAddress:X8}", font, new SolidBrush(labelColor), barX, barY - 15);

            // End address label
            g.DrawString($"0x{maxAddress:X8}", font, new SolidBrush(labelColor), barX + barWidth - 60, barY - 15);

            // Draw segments with actual address gaps preserved
            // Ensure minimum width of 2 pixels for visibility even for very small files
            const int minVisibleWidth = 2;

            foreach (var segment in segments)
            {
                // Calculate position based on actual address
                uint segmentOffsetFromMin = segment.AddressStart - minAddress;
                uint segmentSize = segment.AddressEnd - segment.AddressStart;

                float segmentStartX = barX + (float)(segmentOffsetFromMin * barWidth) / (float)addressRange;
                float segmentWidth = (float)(segmentSize * barWidth) / (float)addressRange;

                // Always draw, but ensure minimum 2 pixels wide for visibility
                int segmentX = (int)segmentStartX;
                int segmentW = Math.Max(minVisibleWidth, (int)Math.Ceiling(segmentWidth));

                // Prevent segments from going outside the bar
                if (segmentX + segmentW > barX + barWidth)
                    segmentW = barX + barWidth - segmentX;

                if (segmentW > 0)
                {
                    var brush = new SolidBrush(segment.Color);

                    // Draw segment
                    g.FillRectangle(brush, segmentX, barY, segmentW, barHeight);
                    g.DrawRectangle(new Pen(Color.FromArgb(20, 20, 20)), segmentX, barY, segmentW, barHeight);

                    // Draw address range on segment if it's wide enough
                    if (segmentW > 80)
                    {
                        string addressText = $"0x{segment.AddressStart:X8}-0x{segment.AddressEnd:X8}";
                        var addressFont = new Font("Segoe UI", 6F);
                        var textBrush = new SolidBrush(Color.White);
                        var stringFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

                        g.DrawString(addressText, addressFont, textBrush, 
                            segmentX + segmentW / 2, barY + barHeight / 2, stringFormat);

                        addressFont.Dispose();
                        textBrush.Dispose();
                    }

                    brush.Dispose();
                }
            }

            font.Dispose();
        }

        private void DrawLegend(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int legendX = 5;
            int legendY = 30;
            int lineHeight = 14;
            int maxColumnsPerRow = 2;
            int columnWidth = (Width - 10) / maxColumnsPerRow;
            int currentColumn = 0;
            int currentRow = 0;

            var font = new Font("Segoe UI", 6.5F);
            var textColor = ThemeIsDark ? Color.FromArgb(200, 200, 200) : Color.FromArgb(50, 50, 50);
            var addressColor = ThemeIsDark ? Color.FromArgb(150, 200, 255) : Color.FromArgb(0, 100, 180);

            foreach (var segment in segments)
            {
                int x = legendX + (currentColumn * columnWidth);
                int y = legendY + (currentRow * lineHeight);

                var colorBox = new Rectangle(x, y, 10, 10);
                g.FillRectangle(new SolidBrush(segment.Color), colorBox);
                g.DrawRectangle(new Pen(Color.FromArgb(50, 50, 50)), colorBox);

                string text = $"{segment.FileName} ({FormatBytes(segment.Size)})";
                g.DrawString(text, font, new SolidBrush(textColor), x + 15, y);

                // Show address range below filename
                string addressText = $"  @ 0x{segment.AddressStart:X8} → 0x{segment.AddressEnd:X8}";
                g.DrawString(addressText, font, new SolidBrush(addressColor), x + 15, y + 9);

                currentColumn++;
                if (currentColumn >= maxColumnsPerRow)
                {
                    currentColumn = 0;
                    currentRow++;
                }
            }

            font.Dispose();
        }

        private void DrawEmptyState(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            var textColor = ThemeIsDark ? Color.FromArgb(150, 150, 150) : Color.FromArgb(120, 120, 120);
            var font = new Font("Segoe UI", 9F);
            var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("No files loaded", font, new SolidBrush(textColor), ClientRectangle, format);
            font.Dispose();
        }

        private string FormatBytes(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB" };
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            return $"{len:F1}{sizes[order]}";
        }
    }
}
