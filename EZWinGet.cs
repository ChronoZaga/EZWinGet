using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EZWinGet
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            try { SetProcessDPIAware(); } catch { }

            bool createdNew;
            using (var mutex = new Mutex(true, "EZWinGet_SingleInstanceMutex", out createdNew))
            {
                if (!createdNew)
                {
                    Theme.ShowMessage("EZWinGet is already running.", TrayApp.LoadIcon(Size.Empty));
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp());
                GC.KeepAlive(mutex);
            }
        }
    }

    internal sealed class Settings
    {
        private const int MaxIntervalHours = 596;

        public int UpdateIntervalHours = 0;
        public bool ShowExitOption = true;
        public bool ShowWinGetConsoleOption = true;
        public bool CheckUpdatesOnUnlock = true;
        public bool ShowBlockUnblockOption = true;

        public static Settings Load(string iniPath)
        {
            var settings = new Settings();

            try
            {
                if (!File.Exists(iniPath))
                {
                    settings.Save(iniPath);
                    return settings;
                }

                foreach (string line in File.ReadAllLines(iniPath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                        continue;

                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string value = line.Substring(eq + 1).Trim();

                    switch (key)
                    {
                        case "updateintervalhours":
                            int hours;
                            if (int.TryParse(value, out hours))
                                settings.UpdateIntervalHours = hours;
                            break;
                        case "showexitoption":
                            settings.ShowExitOption = ParseBool(value, settings.ShowExitOption);
                            break;
                        case "showwingetconsoleoption":
                            settings.ShowWinGetConsoleOption = ParseBool(value, settings.ShowWinGetConsoleOption);
                            break;
                        case "checkupdatesonunlock":
                            settings.CheckUpdatesOnUnlock = ParseBool(value, settings.CheckUpdatesOnUnlock);
                            break;
                        case "showblockunblockoption":
                            settings.ShowBlockUnblockOption = ParseBool(value, settings.ShowBlockUnblockOption);
                            break;
                    }
                }
            }
            catch { }

            settings.UpdateIntervalHours = Math.Max(0, Math.Min(MaxIntervalHours, settings.UpdateIntervalHours));
            return settings;
        }

        private void Save(string iniPath)
        {
            try
            {
                File.WriteAllLines(iniPath, new[]
                {
                    "[Settings]",
                    "UpdateIntervalHours=" + UpdateIntervalHours,
                    "ShowExitOption=" + (ShowExitOption ? "true" : "false"),
                    "ShowWinGetConsoleOption=" + (ShowWinGetConsoleOption ? "true" : "false"),
                    "CheckUpdatesOnUnlock=" + (CheckUpdatesOnUnlock ? "true" : "false"),
                    "ShowBlockUnblockOption=" + (ShowBlockUnblockOption ? "true" : "false")
                });
            }
            catch { }
        }

        private static bool ParseBool(string value, bool fallback)
        {
            switch (value.ToLowerInvariant())
            {
                case "true": case "1": case "yes": return true;
                case "false": case "0": case "no": return false;
                default: return fallback;
            }
        }
    }

    internal static class Theme
    {
        public static readonly Color DarkBack = Color.FromArgb(32, 32, 32);
        public static readonly Color DarkControl = Color.FromArgb(45, 45, 45);
        public static readonly Color DarkHover = Color.FromArgb(62, 62, 62);
        public static readonly Color DarkPressed = Color.FromArgb(75, 75, 75);
        public static readonly Color DarkBorder = Color.FromArgb(90, 90, 90);
        public static readonly Color DarkText = Color.FromArgb(230, 230, 230);

        public static readonly Font OutputFont = new Font("Consolas", 12);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private static readonly float DpiScale = GetDpiScale();

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        public static int S(int pixels)
        {
            return (int)Math.Round(pixels * DpiScale);
        }

        private static float GetDpiScale()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                    return g.DpiX / 96f;
            }
            catch
            {
                return 1f;
            }
        }

        public static bool IsSystemDarkMode()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                    return value is int && (int)value == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void Apply(Form form)
        {
            if (!IsSystemDarkMode())
                return;

            form.BackColor = DarkBack;
            form.ForeColor = DarkText;
            WhenHandleCreated(form, () =>
            {
                int useDark = 1;
                DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
            });
            ApplyToControls(form.Controls);
        }

        public static void Apply(ToolStrip strip)
        {
            bool dark = IsSystemDarkMode();
            strip.Renderer = dark
                ? new ToolStripProfessionalRenderer(new DarkMenuColors())
                : new ToolStripProfessionalRenderer();
            foreach (ToolStripItem item in strip.Items)
                item.ForeColor = dark ? DarkText : SystemColors.MenuText;
        }

        public static void ShowMessage(string text, Icon icon)
        {
            using (var form = new Form
            {
                Text = "EZWinGet",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterScreen,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                TopMost = true
            })
            {
                if (icon != null)
                    form.Icon = icon;
                else
                    form.ShowIcon = false;

                var label = new Label { Text = text, AutoSize = true, Location = new Point(S(20), S(20)) };
                var ok = new Button { Text = "OK", Size = new Size(S(90), S(30)), DialogResult = DialogResult.OK };
                form.Controls.Add(label);
                form.Controls.Add(ok);

                Size textSize = label.PreferredSize;
                int width = Math.Max(S(260), textSize.Width + S(40));
                ok.Location = new Point(width - ok.Width - S(15), S(20) + textSize.Height + S(20));
                form.ClientSize = new Size(width, ok.Bottom + S(15));
                form.AcceptButton = ok;
                form.CancelButton = ok;
                Apply(form);
                form.ShowDialog();
            }
        }

        private sealed class DarkMenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return DarkControl; } }
            public override Color ImageMarginGradientBegin { get { return DarkControl; } }
            public override Color ImageMarginGradientMiddle { get { return DarkControl; } }
            public override Color ImageMarginGradientEnd { get { return DarkControl; } }
            public override Color MenuBorder { get { return DarkBorder; } }
            public override Color MenuItemBorder { get { return DarkHover; } }
            public override Color MenuItemSelected { get { return DarkHover; } }
            public override Color SeparatorDark { get { return DarkBorder; } }
            public override Color SeparatorLight { get { return DarkControl; } }
        }

        private static void ApplyToControls(Control.ControlCollection controls)
        {
            foreach (Control control in controls)
            {
                control.ForeColor = DarkText;

                Button button = control as Button;
                TextBox textBox = control as TextBox;
                if (button != null)
                {
                    button.FlatStyle = FlatStyle.Flat;
                    button.BackColor = DarkControl;
                    button.FlatAppearance.BorderColor = DarkBorder;
                    button.FlatAppearance.MouseOverBackColor = DarkHover;
                    button.FlatAppearance.MouseDownBackColor = DarkPressed;
                }
                else if (textBox != null)
                {
                    textBox.BackColor = DarkControl;
                    textBox.BorderStyle = BorderStyle.FixedSingle;
                    WhenHandleCreated(textBox, () => SetWindowTheme(textBox.Handle, "DarkMode_Explorer", null));
                }
                else
                {
                    control.BackColor = DarkBack;
                }

                ApplyToControls(control.Controls);
            }
        }

        private static void WhenHandleCreated(Control control, Action action)
        {
            if (control.IsHandleCreated)
                action();
            else
                control.HandleCreated += (s, e) => action();
        }
    }

    internal sealed class TrayApp : ApplicationContext
    {
        private const string AppName = "EZWinGet";
        private const string IconResource = "EZWinGet.EZ.ico";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const int CheckTimeoutMs = 5 * 60 * 1000;
        private const int ErrorCancelled = 1223;

        private const string CheckArgs = "upgrade --include-unknown --accept-source-agreements";
        private const string TitleScript = "$host.UI.RawUI.WindowTitle = 'EZWinGet'; ";
        private const string InstallScript = TitleScript +
            "winget upgrade --all -h --include-unknown --accept-package-agreements --accept-source-agreements; pause";

        private const string ConsoleScript = TitleScript +
            "Set-Location C:\\; function prompt { $PWD.Drive.Name + ':\\> ' }; winget";

        private const string ListScript =
            "$host.UI.RawUI.WindowTitle = 'EZWinGet - Block / UnBlock Upgrade'; Clear-Host; " +
            "Write-Host '=== Installed Apps ===' -ForegroundColor Cyan; winget list; Write-Host ''; " +
            "Write-Host '=== Blocked Apps ===' -ForegroundColor Cyan; winget pin list; Write-Host ''; " +
            "Write-Host 'Use the popup window to Block or Unblock apps.' -ForegroundColor Yellow";

        private static readonly Regex EscapeCodes = new Regex(@"\x1B\[[0-9;?]*[A-Za-z]");

        private readonly Settings _settings;
        private readonly Control _ui;
        private readonly Icon _trayIcon;
        private readonly Icon _formIcon;
        private readonly NotifyIcon _tray;
        private readonly System.Windows.Forms.Timer _timer;

        private Form _upgradePopup;
        private Form _pinDialog;
        private Process _listConsole;
        private bool _checking;

        public TrayApp()
        {
            _settings = Settings.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "EZWinGet.ini"));

            _ui = new Control();
            IntPtr forceHandle = _ui.Handle;

            _trayIcon = LoadIcon(SystemInformation.SmallIconSize);
            _formIcon = LoadIcon(Size.Empty);

            var menu = new ContextMenuStrip();
            menu.Items.Add("Check for Upgrades Now", null, (s, e) => CheckUpgrades());
            menu.Items.Add("Install Upgrades", null, (s, e) => InstallUpgrades());
            if (_settings.ShowBlockUnblockOption)
                menu.Items.Add("Block/UnBlock Upgrade", null, (s, e) => ShowPinDialog());
            if (_settings.ShowWinGetConsoleOption)
                menu.Items.Add("Open WinGet Console", null, (s, e) => OpenWinGetConsole());
            if (_settings.ShowExitOption)
                menu.Items.Add("Exit", null, (s, e) => ExitThread());
            Theme.Apply(menu);
            menu.Opening += (s, e) => Theme.Apply(menu);

            string version = Application.ProductVersion;
            _tray = new NotifyIcon
            {
                Icon = _trayIcon,
                Text = string.IsNullOrEmpty(version) ? AppName : AppName + " " + version,
                ContextMenuStrip = menu,
                Visible = true
            };

            if (_settings.UpdateIntervalHours > 0)
            {
                _timer = new System.Windows.Forms.Timer { Interval = _settings.UpdateIntervalHours * 60 * 60 * 1000 };
                _timer.Tick += (s, e) => CheckUpgrades();
                _timer.Start();
            }

            if (_settings.CheckUpdatesOnUnlock)
                SystemEvents.SessionSwitch += OnSessionSwitch;

            RegisterAutoStart();

            _ui.BeginInvoke(new Action(CheckUpgrades));
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            if (_timer != null)
                _timer.Dispose();
            CloseForm(_upgradePopup);
            CloseForm(_pinDialog);
            KillListConsole();
            _tray.Visible = false;
            _tray.Dispose();
            _ui.Dispose();
            base.ExitThreadCore();
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason != SessionSwitchReason.SessionUnlock)
                return;
            try { _ui.BeginInvoke(new Action(CheckUpgrades)); }
            catch (InvalidOperationException) { }
        }

        private async void CheckUpgrades()
        {
            if (_checking)
                return;
            _checking = true;
            try
            {
                string output = await Task.Run(() => RunWingetCapture(CheckArgs));
                ShowUpgradePopup(CleanOutput(output));
            }
            catch (Exception)
            {
                ShowError("Upgrade check failed.");
            }
            finally
            {
                _checking = false;
            }
        }

        private static string RunWingetCapture(string args)
        {
            var psi = new ProcessStartInfo("winget", args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            try
            {
                using (Process process = Process.Start(psi))
                {
                    Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                    Task<string> stderr = process.StandardError.ReadToEndAsync();
                    if (!Task.WaitAll(new Task[] { stdout, stderr }, CheckTimeoutMs))
                    {
                        try { process.Kill(); } catch { }
                        return "WinGet timed out.";
                    }
                    process.WaitForExit();

                    string error = stderr.Result.Trim();
                    return error.Length > 0 ? stdout.Result + "\n" + error : stdout.Result;
                }
            }
            catch (Win32Exception)
            {
                return "WinGet not found.";
            }
        }

        private static string CleanOutput(string raw)
        {
            var kept = new List<string>();
            foreach (string piece in EscapeCodes.Replace(raw, "").Replace("\r\n", "\n").Split('\n'))
            {
                string line = piece;
                int cr = line.LastIndexOf('\r');
                if (cr >= 0)
                    line = line.Substring(cr + 1);
                line = line.TrimEnd();

                string trimmed = line.Trim();
                bool spinner = trimmed.Length == 1 && "-\\|/".IndexOf(trimmed[0]) >= 0;
                bool progressBar = trimmed.IndexOf('\u2588') >= 0 || trimmed.IndexOf('\u2592') >= 0;
                if (spinner || progressBar || (trimmed.Length == 0 && kept.Count == 0))
                    continue;

                kept.Add(line);
            }

            while (kept.Count > 0 && kept[kept.Count - 1].Trim().Length == 0)
                kept.RemoveAt(kept.Count - 1);

            string text = string.Join("\r\n", kept);
            if (text.Length == 0)
                return "No output from WinGet.";
            if (text.Trim() == "No installed package found matching input criteria.")
                return "No updates found.";
            return text;
        }

        private void ShowUpgradePopup(string text)
        {
            CloseForm(_upgradePopup);

            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            int textWidth = 0;
            foreach (string line in text.Split(new[] { "\r\n" }, StringSplitOptions.None))
                textWidth = Math.Max(textWidth, TextRenderer.MeasureText(line, Theme.OutputFont).Width);

            int width = Math.Max(Theme.S(400), textWidth + Theme.S(40) + SystemInformation.VerticalScrollBarWidth);
            width = Math.Min(width * 2, area.Width - Theme.S(40));
            int height = Math.Min(Theme.S(600), area.Height - Theme.S(40));

            var form = new Form
            {
                Text = "EZWinGet - Available Upgrades?",
                Icon = _formIcon,
                Size = new Size(width, height),
                FormBorderStyle = FormBorderStyle.Sizable,
                StartPosition = FormStartPosition.CenterScreen,
                TopMost = true,
                Opacity = 0.99
            };

            var textBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                WordWrap = false,
                ScrollBars = ScrollBars.Both,
                Dock = DockStyle.Fill,
                Text = text,
                Font = Theme.OutputFont,
                TabStop = false
            };

            var installButton = new Button { Text = "Install Upgrades", Dock = DockStyle.Bottom, Height = Theme.S(40) };
            installButton.Click += (s, e) =>
            {
                form.Close();
                InstallUpgrades();
            };

            var okButton = new Button { Text = "OK", Dock = DockStyle.Bottom, Height = Theme.S(60) };
            okButton.Click += (s, e) => form.Close();

            form.Controls.Add(textBox);
            form.Controls.Add(installButton);
            form.Controls.Add(okButton);
            form.CancelButton = okButton;
            Theme.Apply(form);

            form.Shown += (s, e) =>
            {
                textBox.Select(0, 0);
                form.ActiveControl = okButton;
                form.Activate();
            };
            form.FormClosed += (s, e) =>
            {
                if (_upgradePopup == form)
                    _upgradePopup = null;
            };

            _upgradePopup = form;
            form.Show();
        }

        private void InstallUpgrades()
        {
            StartAndForget(InstallScript, false);
        }

        private void OpenWinGetConsole()
        {
            StartAndForget(ConsoleScript, true);
        }

        private void StartAndForget(string script, bool noExit)
        {
            try
            {
                Process process = StartPowerShell(script, true, noExit);
                if (process != null)
                    process.Dispose();
            }
            catch (Exception)
            {
                ShowError("Couldn't start PowerShell.");
            }
        }

        private void ShowPinDialog()
        {
            if (_pinDialog != null && !_pinDialog.IsDisposed)
            {
                _pinDialog.Activate();
                return;
            }

            StartListConsole();

            var form = new Form
            {
                Text = "Block / UnBlock App",
                Icon = _formIcon,
                ClientSize = new Size(Theme.S(500), Theme.S(170)),
                StartPosition = FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };

            var label = new Label { Text = "Enter exact App ID:", Location = new Point(Theme.S(20), Theme.S(20)), AutoSize = true };
            var txtId = new TextBox
            {
                Location = new Point(Theme.S(20), Theme.S(45)),
                Width = Theme.S(460),
                Font = new Font("Consolas", 10)
            };
            var btnBlock = new Button { Text = "Block", Location = new Point(Theme.S(20), Theme.S(85)), Size = new Size(Theme.S(120), Theme.S(35)) };
            var btnUnblock = new Button { Text = "Unblock", Location = new Point(Theme.S(150), Theme.S(85)), Size = new Size(Theme.S(120), Theme.S(35)) };
            var btnClose = new Button { Text = "Close", Location = new Point(Theme.S(280), Theme.S(85)), Size = new Size(Theme.S(100), Theme.S(35)) };
            var status = new Label { Text = "", Location = new Point(Theme.S(20), Theme.S(135)), AutoSize = true };

            Func<bool, Task> runPin = async block =>
            {
                string id = txtId.Text.Trim();
                if (id.Length == 0)
                {
                    status.Text = "Enter an App ID.";
                    return;
                }

                txtId.Enabled = btnBlock.Enabled = btnUnblock.Enabled = false;
                status.Text = "Working...";
                string result;
                try
                {
                    result = await RunPinCommand(id, block);
                }
                catch (Exception)
                {
                    result = "Couldn't start PowerShell.";
                }

                if (form.IsDisposed)
                    return;
                status.Text = result;
                txtId.Enabled = btnBlock.Enabled = btnUnblock.Enabled = true;
            };

            btnBlock.Click += async (s, e) => await runPin(true);
            btnUnblock.Click += async (s, e) => await runPin(false);
            btnClose.Click += (s, e) => form.Close();

            form.Controls.Add(label);
            form.Controls.Add(txtId);
            form.Controls.Add(btnBlock);
            form.Controls.Add(btnUnblock);
            form.Controls.Add(btnClose);
            form.Controls.Add(status);
            form.CancelButton = btnClose;
            Theme.Apply(form);

            form.FormClosed += (s, e) =>
            {
                KillListConsole();
                if (_pinDialog == form)
                    _pinDialog = null;
            };

            _pinDialog = form;
            form.Show();
            form.Activate();
        }

        private async Task<string> RunPinCommand(string id, bool block)
        {
            string script = TitleScript + "winget pin " + (block ? "add" : "remove") +
                            " --id " + PsQuote(id) + (block ? " --blocking" : "") + "; exit $LASTEXITCODE";

            Process process = StartPowerShell(script, true, false);
            if (process == null)
                return "Cancelled.";

            int exitCode;
            using (process)
            {
                await Task.Run(() => process.WaitForExit());
                exitCode = process.ExitCode;
            }

            if (exitCode != 0)
                return "Failed (code 0x" + ((uint)exitCode).ToString("X8") + ").";

            RestartListConsole();
            return (block ? "Blocked: " : "Unblocked: ") + id;
        }

        private void StartListConsole()
        {
            try { _listConsole = StartPowerShell(ListScript, false, true); }
            catch (Exception) { _listConsole = null; }
        }

        private void RestartListConsole()
        {
            if (_pinDialog == null || _pinDialog.IsDisposed)
                return;
            KillListConsole();
            StartListConsole();
        }

        private void KillListConsole()
        {
            if (_listConsole == null)
                return;
            try
            {
                if (!_listConsole.HasExited)
                    _listConsole.Kill();
            }
            catch { }
            _listConsole.Dispose();
            _listConsole = null;
        }

        private static Process StartPowerShell(string script, bool elevate, bool noExit)
        {
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var psi = new ProcessStartInfo("powershell.exe",
                "-NoProfile " + (noExit ? "-NoExit " : "") + "-EncodedCommand " + encoded)
            {
                UseShellExecute = true
            };
            if (elevate)
                psi.Verb = "runas";

            try
            {
                return Process.Start(psi);
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode == ErrorCancelled)
                    return null;
                throw;
            }
        }

        private static string PsQuote(string text)
        {
            var sb = new StringBuilder("'");
            foreach (char c in text)
            {
                sb.Append(c);
                if (c == '\'' || c == '\u2018' || c == '\u2019' || c == '\u201A' || c == '\u201B')
                    sb.Append(c);
            }
            return sb.Append('\'').ToString();
        }

        internal static Icon LoadIcon(Size size)
        {
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(IconResource))
                {
                    if (stream != null)
                        return size.IsEmpty ? new Icon(stream) : new Icon(stream, size);
                }
            }
            catch { }

            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null)
                    return exeIcon;
            }
            catch { }

            return SystemIcons.Application;
        }

        private static void RegisterAutoStart()
        {
            try
            {
                string value = "\"" + Application.ExecutablePath + "\"";
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key != null && !string.Equals(key.GetValue(AppName) as string, value, StringComparison.OrdinalIgnoreCase))
                        key.SetValue(AppName, value);
                }
            }
            catch { }
        }

        private static void CloseForm(Form form)
        {
            if (form != null && !form.IsDisposed)
                form.Close();
        }

        private void ShowError(string message)
        {
            Theme.ShowMessage(message, _formIcon);
        }
    }
}
