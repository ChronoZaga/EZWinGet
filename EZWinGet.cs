using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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
                    Theme.ShowMessage("EZWinGet is already running.", TrayApp.LoadIcon(Size.Empty, !Theme.IsSystemDarkMode()));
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
        public bool ShowAutostartChange = false;
        public bool EnableAutostartOnLaunch = true;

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
                        case "showautostartchange":
                            settings.ShowAutostartChange = ParseBool(value, settings.ShowAutostartChange);
                            break;
                        case "enableautostartonlaunch":
                            settings.EnableAutostartOnLaunch = ParseBool(value, settings.EnableAutostartOnLaunch);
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
                    "ShowBlockUnblockOption=" + (ShowBlockUnblockOption ? "true" : "false"),
                    "ShowAutostartChange=" + (ShowAutostartChange ? "true" : "false"),
                    "EnableAutostartOnLaunch=" + (EnableAutostartOnLaunch ? "true" : "false")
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

        // App windows follow "Choose your app mode".
        public static bool IsSystemDarkMode()
        {
            return ReadPersonalize("AppsUseLightTheme") == 0;
        }

        // The taskbar and tray follow "Choose your default Windows mode".
        public static bool IsTaskbarLight()
        {
            return ReadPersonalize("SystemUsesLightTheme") == 1;
        }

        private static int ReadPersonalize(string name)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object value = key == null ? null : key.GetValue(name);
                    return value is int ? (int)value : -1;
                }
            }
            catch
            {
                return -1;
            }
        }

        public static void Apply(Form form)
        {
            if (!IsSystemDarkMode())
                return;

            form.BackColor = DarkBack;
            form.ForeColor = DarkText;
            SetDarkTitleBar(form);
            ApplyToControls(form.Controls);
        }

        public static void SetDarkTitleBar(Form form)
        {
            WhenHandleCreated(form, () =>
            {
                int useDark = 1;
                DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
            });
        }

        public static void SetControlTheme(Control control, string theme)
        {
            WhenHandleCreated(control, () => SetWindowTheme(control.Handle, theme, null));
        }

        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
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

    internal sealed class Palette
    {
        public bool Dark;
        public Color Window, Card, Footer, Border, RowLine, Text, Muted, AccentText;
        public Color AccentBack, AccentHover, AccentPressed, AccentFore;
        public Color ButtonBack, ButtonHover, ButtonPressed, ButtonBorder;
        public Color Success, SuccessFore;
        public Color Caution, CautionFore;

        public static Palette Current()
        {
            return Theme.IsSystemDarkMode() ? CreateDark() : CreateLight();
        }

        private static Palette CreateLight()
        {
            return new Palette
            {
                Dark = false,
                Window = Rgb(0xF3F3F3),
                Card = Rgb(0xFFFFFF),
                Footer = Rgb(0xEBEBEB),
                Border = Rgb(0xDEDEDE),
                RowLine = Rgb(0xF0F0F0),
                Text = Rgb(0x1B1B1B),
                Muted = Rgb(0x5F5F5F),
                AccentText = Rgb(0x005FB8),
                AccentBack = Rgb(0x005FB8),
                AccentHover = Rgb(0x1A6FBF),
                AccentPressed = Rgb(0x3380C6),
                AccentFore = Rgb(0xFFFFFF),
                ButtonBack = Rgb(0xFBFBFB),
                ButtonHover = Rgb(0xF3F3F3),
                ButtonPressed = Rgb(0xEAEAEA),
                ButtonBorder = Rgb(0xCFCFCF),
                Success = Rgb(0x0F7B0F),
                SuccessFore = Rgb(0xFFFFFF),
                Caution = Rgb(0x9D5D00),
                CautionFore = Rgb(0xFFFFFF)
            };
        }

        private static Palette CreateDark()
        {
            return new Palette
            {
                Dark = true,
                Window = Rgb(0x202020),
                Card = Rgb(0x2B2B2B),
                Footer = Rgb(0x1B1B1B),
                Border = Rgb(0x3B3B3B),
                RowLine = Rgb(0x353535),
                Text = Rgb(0xF0F0F0),
                Muted = Rgb(0xA8A8A8),
                AccentText = Rgb(0x60CDFF),
                AccentBack = Rgb(0x60CDFF),
                AccentHover = Rgb(0x58B9E6),
                AccentPressed = Rgb(0x4FA4CC),
                AccentFore = Rgb(0x000000),
                ButtonBack = Rgb(0x2D2D2D),
                ButtonHover = Rgb(0x353535),
                ButtonPressed = Rgb(0x282828),
                ButtonBorder = Rgb(0x454545),
                Success = Rgb(0x6CCB5F),
                SuccessFore = Rgb(0x000000),
                Caution = Rgb(0xFCE100),
                CautionFore = Rgb(0x000000)
            };
        }

        private static Color Rgb(int rgb)
        {
            return Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }
    }

    internal sealed class PaintPanel : Panel
    {
        public PaintPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
    }

    internal sealed class RoundButton : Button
    {
        private readonly Palette _p;
        private readonly bool _accent;
        private bool _hover;
        private bool _down;

        public RoundButton(string text, bool accent, Palette p)
        {
            _p = p;
            _accent = accent;
            Text = text;
            Font = UpgradeWindow.UiFont;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Size = new Size(Math.Max(Theme.S(110), TextRenderer.MeasureText(text, Font).Width + Theme.S(36)), Theme.S(34));
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _down = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _down = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color back = _accent
                ? (_down ? _p.AccentPressed : _hover ? _p.AccentHover : _p.AccentBack)
                : (_down ? _p.ButtonPressed : _hover ? _p.ButtonHover : _p.ButtonBack);
            Color fore = _accent ? _p.AccentFore : _p.Text;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = Theme.RoundedRect(rect, Theme.S(5)))
            using (var brush = new SolidBrush(back))
            {
                g.FillPath(brush, path);
                if (!_accent)
                {
                    using (var pen = new Pen(_p.ButtonBorder))
                        g.DrawPath(pen, path);
                }
            }

            if (Focused && ShowFocusCues)
            {
                float inset = Theme.S(3);
                var ring = new RectangleF(rect.X + inset, rect.Y + inset, rect.Width - inset * 2, rect.Height - inset * 2);
                using (GraphicsPath path = Theme.RoundedRect(ring, Theme.S(3)))
                using (var pen = new Pen(fore))
                    g.DrawPath(pen, path);
            }

            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class WingetTable
    {
        public string[] Headers;
        public readonly List<string[]> Rows = new List<string[]>();
        public int[] Widths;
    }

    internal sealed class OutputBlock
    {
        public WingetTable Table;
        public string Note;
    }

    // Splits WinGet's text output into tables (header, dashed rule, rows) and plain note lines.
    internal static class OutputParser
    {
        public static List<OutputBlock> Parse(string text, out bool foundTable)
        {
            string[] lines = text.Split(new[] { "\r\n" }, StringSplitOptions.None);
            var blocks = new List<OutputBlock>();
            foundTable = false;

            int i = 0;
            while (i < lines.Length)
            {
                string line = lines[i];
                if (line.Trim().Length > 0 && i + 1 < lines.Length && IsRule(lines[i + 1]))
                {
                    int[] starts = ColumnStarts(line);
                    if (starts.Length >= 2)
                    {
                        var table = new WingetTable { Headers = Cut(line, starts) };
                        int j = i + 2;
                        string[] cells;
                        while (j < lines.Length && TryRow(lines[j], starts, out cells))
                        {
                            table.Rows.Add(cells);
                            j++;
                        }

                        if (table.Rows.Count > 0)
                        {
                            blocks.Add(new OutputBlock { Table = table });
                            foundTable = true;
                            i = j;
                            continue;
                        }
                    }
                }

                if (line.Trim().Length > 0 && !IsRule(line))
                    blocks.Add(new OutputBlock { Note = line.Trim() });
                i++;
            }

            if (!foundTable)
            {
                blocks.Clear();
                foreach (string line in lines)
                    blocks.Add(new OutputBlock { Note = line });
            }
            return blocks;
        }

        private static bool IsRule(string line)
        {
            string t = line.Trim();
            if (t.Length < 3)
                return false;
            foreach (char c in t)
            {
                if (c != '-' && c != '─')
                    return false;
            }
            return true;
        }

        private static bool TryRow(string line, int[] starts, out string[] cells)
        {
            cells = null;
            if (line.Trim().Length == 0 || IsRule(line))
                return false;

            for (int n = 1; n < starts.Length; n++)
            {
                int idx = IndexAtColumn(line, starts[n]);
                if (idx > 0 && idx < line.Length && line[idx - 1] != ' ')
                    return false;
            }

            cells = Cut(line, starts);
            return cells[1].Length > 0;
        }

        private static int[] ColumnStarts(string header)
        {
            var starts = new List<int>();
            int col = 0;
            bool prevSpace = true;
            for (int k = 0; k < header.Length; k++)
            {
                bool space = header[k] == ' ';
                if (!space && prevSpace)
                    starts.Add(col);
                prevSpace = space;
                col += CharWidth(header, k);
            }
            return starts.ToArray();
        }

        private static string[] Cut(string line, int[] starts)
        {
            var cells = new string[starts.Length];
            for (int n = 0; n < starts.Length; n++)
            {
                int from = IndexAtColumn(line, starts[n]);
                int to = n + 1 < starts.Length ? IndexAtColumn(line, starts[n + 1]) : line.Length;
                cells[n] = to > from ? line.Substring(from, to - from).Trim() : "";
            }
            return cells;
        }

        // WinGet pads columns by console width, where East Asian and emoji characters take two cells.
        private static int IndexAtColumn(string line, int column)
        {
            int col = 0;
            for (int k = 0; k < line.Length; k++)
            {
                if (col >= column)
                    return k;
                col += CharWidth(line, k);
            }
            return line.Length;
        }

        private static int CharWidth(string s, int k)
        {
            char c = s[k];
            if (char.IsLowSurrogate(c))
                return 0;
            if (char.IsHighSurrogate(c))
                return 2;
            bool wide = (c >= 0x1100 && c <= 0x115F) || (c >= 0x2E80 && c <= 0xA4CF) ||
                        (c >= 0xAC00 && c <= 0xD7A3) || (c >= 0xF900 && c <= 0xFAFF) ||
                        (c >= 0xFE30 && c <= 0xFE4F) || (c >= 0xFF00 && c <= 0xFF60) ||
                        (c >= 0xFFE0 && c <= 0xFFE6);
            return wide ? 2 : 1;
        }
    }

    internal sealed class UpgradeView : Panel
    {
        private const TextFormatFlags CellFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                                                  TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        private const int AvailableColumn = 3;

        private readonly List<OutputBlock> _blocks;
        private readonly Palette _p;
        private readonly bool _mono;
        private readonly int[] _tops;
        private readonly int _rowH;
        private readonly int _noteH;
        private readonly int _padX;

        public readonly int ContentWidth;
        public readonly int ContentHeight;

        public UpgradeView(List<OutputBlock> blocks, bool mono, Palette p)
        {
            _blocks = blocks;
            _p = p;
            _mono = mono;
            _padX = Theme.S(14);

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = p.Card;
            AutoScroll = true;

            Font noteFont = mono ? UpgradeWindow.MonoFont : UpgradeWindow.UiFont;
            _rowH = Measure("Ag", UpgradeWindow.UiFont).Height + Theme.S(16);
            _noteH = Measure("Ag", noteFont).Height + (mono ? Theme.S(2) : Theme.S(10));

            _tops = new int[blocks.Count];
            int y = Theme.S(4);
            int width = 0;
            for (int b = 0; b < blocks.Count; b++)
            {
                if (b > 0 && (blocks[b - 1].Table != null || blocks[b].Table != null))
                    y += Theme.S(12);
                _tops[b] = y;

                WingetTable table = blocks[b].Table;
                if (table == null)
                {
                    width = Math.Max(width, Measure(blocks[b].Note, noteFont).Width + _padX * 2);
                    y += _noteH;
                    continue;
                }

                table.Widths = new int[table.Headers.Length];
                for (int c = 0; c < table.Headers.Length; c++)
                {
                    int w = Measure(table.Headers[c], UpgradeWindow.SemiFont).Width;
                    foreach (string[] row in table.Rows)
                        w = Math.Max(w, Measure(row[c], CellFont(c)).Width);
                    table.Widths[c] = w + _padX * 2;
                }

                int tableWidth = 0;
                foreach (int w in table.Widths)
                    tableWidth += w;
                width = Math.Max(width, tableWidth);
                y += _rowH * (table.Rows.Count + 1);
            }

            ContentWidth = width;
            ContentHeight = y + Theme.S(6);
            AutoScrollMinSize = new Size(ContentWidth, ContentHeight);
        }

        private static Size Measure(string text, Font font)
        {
            return TextRenderer.MeasureText(text, font, Size.Empty, CellFlags);
        }

        private static Font CellFont(int column)
        {
            return column == AvailableColumn ? UpgradeWindow.SemiFont : UpgradeWindow.UiFont;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int ox = AutoScrollPosition.X;
            int oy = AutoScrollPosition.Y;
            int fullW = Math.Max(ContentWidth, ClientSize.Width);

            using (var headerLine = new Pen(_p.Border))
            using (var rowLine = new Pen(_p.RowLine))
            {
                for (int b = 0; b < _blocks.Count; b++)
                {
                    int y = _tops[b] + oy;
                    WingetTable table = _blocks[b].Table;

                    if (table == null)
                    {
                        TextRenderer.DrawText(g, _blocks[b].Note, _mono ? UpgradeWindow.MonoFont : UpgradeWindow.UiFont,
                            new Rectangle(ox + _padX, y, fullW, _noteH), _mono ? _p.Text : _p.Muted, CellFlags);
                        continue;
                    }

                    DrawRow(g, table, table.Headers, ox, y, true);
                    y += _rowH;
                    g.DrawLine(headerLine, ox + _padX, y - 1, ox + fullW - _padX, y - 1);

                    for (int r = 0; r < table.Rows.Count; r++)
                    {
                        DrawRow(g, table, table.Rows[r], ox, y, false);
                        y += _rowH;
                        if (r < table.Rows.Count - 1)
                            g.DrawLine(rowLine, ox + _padX, y - 1, ox + fullW - _padX, y - 1);
                    }
                }
            }
        }

        private void DrawRow(Graphics g, WingetTable table, string[] cells, int ox, int y, bool header)
        {
            int x = ox;
            for (int c = 0; c < cells.Length; c++)
            {
                Font font;
                Color color;
                if (header)
                {
                    font = UpgradeWindow.SemiFont;
                    color = _p.Muted;
                }
                else if (c == 0)
                {
                    font = UpgradeWindow.UiFont;
                    color = _p.Text;
                }
                else if (c == AvailableColumn)
                {
                    font = UpgradeWindow.SemiFont;
                    color = _p.AccentText;
                }
                else
                {
                    font = UpgradeWindow.UiFont;
                    color = _p.Muted;
                }

                int w = table.Widths[c];
                TextRenderer.DrawText(g, cells[c], font, new Rectangle(x + _padX, y, w - _padX, _rowH), color, CellFlags);
                x += w;
            }
        }
    }

    internal sealed class UpgradeWindow : Form
    {
        internal static readonly Font UiFont = new Font("Segoe UI", 10f);
        internal static readonly Font SemiFont = new Font("Segoe UI Semibold", 10f);
        internal static readonly Font HeadingFont = new Font("Segoe UI Semibold", 15f);
        internal static readonly Font SubFont = new Font("Segoe UI", 9.5f);
        internal static readonly Font MonoFont = new Font("Consolas", 11f);

        private const TextFormatFlags HeaderFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        private static readonly Regex CountLine = new Regex(@"^\d+ upgrades? available\.?$", RegexOptions.IgnoreCase);

        private readonly string _raw;

        public UpgradeWindow(string text, Icon formIcon, Action install)
        {
            _raw = text;
            Palette p = Palette.Current();

            bool foundTable;
            List<OutputBlock> blocks = OutputParser.Parse(text, out foundTable);
            bool upToDate = text == TrayApp.NoUpdatesText;

            int upgrades = 0;
            foreach (OutputBlock block in blocks)
            {
                if (block.Table != null)
                {
                    upgrades = block.Table.Rows.Count;
                    break;
                }
            }

            string time = DateTime.Now.ToString("t");
            string heading;
            string sub;
            if (upToDate)
            {
                heading = "You're up to date";
                sub = "No upgrades found · Checked " + time;
                blocks.Clear();
            }
            else if (foundTable)
            {
                heading = upgrades == 1 ? "1 upgrade available" : upgrades + " upgrades available";
                sub = "Checked " + time;
                blocks.RemoveAll(b => b.Table == null && CountLine.IsMatch(b.Note));
            }
            else
            {
                heading = "Encountered an issue...";
                sub = "Tried " + time;
            }

            Text = "EZWinGet - Upgrades";
            Icon = formIcon;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            Opacity = 0.99;
            KeyPreview = true;
            BackColor = p.Window;
            ForeColor = p.Text;
            Font = UiFont;
            if (p.Dark)
                Theme.SetDarkTitleBar(this);

            // Header: status icon, heading and timestamp, left-aligned with the card below.
            // Green checkmark when up to date, up arrow when upgrades are available,
            // amber warning when the check failed or WinGet said something unexpected.
            StatusIcon status = upToDate ? StatusIcon.Check
                : foundTable ? StatusIcon.Arrow
                : StatusIcon.Warning;
            int iconX = Theme.S(24);
            int iconSize = Theme.S(36);
            int textX = iconX + iconSize + Theme.S(14);
            Size headingSize = TextRenderer.MeasureText(heading, HeadingFont, Size.Empty, HeaderFlags);
            Size subSize = TextRenderer.MeasureText(sub, SubFont, Size.Empty, HeaderFlags);
            var header = new PaintPanel { Dock = DockStyle.Top, Height = Theme.S(80), BackColor = p.Window };
            header.Paint += (s, e) =>
            {
                DrawStatusIcon(e.Graphics, new Rectangle(iconX, (header.Height - iconSize) / 2, iconSize, iconSize), status, p);

                int top = (header.Height - (headingSize.Height + Theme.S(2) + subSize.Height)) / 2;
                TextRenderer.DrawText(e.Graphics, heading, HeadingFont, new Point(textX, top), p.Text, HeaderFlags);
                TextRenderer.DrawText(e.Graphics, sub, SubFont, new Point(textX, top + headingSize.Height + Theme.S(2)), p.Muted, HeaderFlags);
            };

            // Footer: buttons on the right.
            bool hasUpgrades = upgrades > 0;
            var footer = new PaintPanel { Dock = DockStyle.Bottom, Height = Theme.S(68), BackColor = p.Footer };
            footer.Paint += (s, e) =>
            {
                using (var pen = new Pen(p.Border))
                    e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };

            var installButton = new RoundButton("Install Upgrades", hasUpgrades, p);
            var closeButton = new RoundButton("Close", !hasUpgrades, p);
            installButton.Click += (s, e) =>
            {
                Close();
                install();
            };
            closeButton.Click += (s, e) => Close();
            footer.Controls.Add(installButton);
            footer.Controls.Add(closeButton);
            CancelButton = closeButton;

            Action placeButtons = () =>
            {
                int y = (footer.Height - closeButton.Height) / 2;
                closeButton.Location = new Point(footer.ClientSize.Width - Theme.S(24) - closeButton.Width, y);
                installButton.Location = new Point(closeButton.Left - Theme.S(8) - installButton.Width, y);
            };
            footer.Resize += (s, e) => placeButtons();

            // Body: rounded card holding the upgrade table.
            UpgradeView view = null;
            if (blocks.Count > 0)
            {
                view = new UpgradeView(blocks, !foundTable, p) { Dock = DockStyle.Fill };
                Theme.SetControlTheme(view, p.Dark ? "DarkMode_Explorer" : "Explorer");

                var copy = new ContextMenuStrip();
                copy.Items.Add("Copy", null, (s, e) => CopyOutput());
                Theme.Apply(copy);
                view.ContextMenuStrip = copy;

                var card = new PaintPanel { Dock = DockStyle.Fill, BackColor = p.Window, Padding = new Padding(Theme.S(4)) };
                card.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    var r = new RectangleF(0.5f, 0.5f, card.Width - 1f, card.Height - 1f);
                    using (GraphicsPath path = Theme.RoundedRect(r, Theme.S(8)))
                    using (var brush = new SolidBrush(p.Card))
                    using (var pen = new Pen(p.Border))
                    {
                        e.Graphics.FillPath(brush, path);
                        e.Graphics.DrawPath(pen, path);
                    }
                };
                card.Controls.Add(view);

                var body = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = p.Window,
                    Padding = new Padding(Theme.S(24), 0, Theme.S(24), Theme.S(20))
                };
                body.Controls.Add(card);
                Controls.Add(body);
            }
            Controls.Add(header);
            Controls.Add(footer);

            // Size to fit the content, within the screen.
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            int buttonsWidth = installButton.Width + closeButton.Width + Theme.S(8) + Theme.S(48);
            int minWidth = Math.Max(Theme.S(440), Math.Max(buttonsWidth, textX + Math.Max(headingSize.Width, subSize.Width) + Theme.S(24)));
            if (view != null)
            {
                int width = view.ContentWidth + Theme.S(48) + Theme.S(8) + SystemInformation.VerticalScrollBarWidth;
                int height = header.Height + view.ContentHeight + Theme.S(8) + Theme.S(20) + footer.Height;
                ClientSize = new Size(
                    Clamp(width, Math.Max(minWidth, Theme.S(560)), area.Width - Theme.S(80)),
                    Clamp(height, Theme.S(300), Math.Min(Theme.S(720), area.Height - Theme.S(80))));
                MinimumSize = new Size(Theme.S(460), Theme.S(320));
            }
            else
            {
                FormBorderStyle = FormBorderStyle.FixedSingle;
                MaximizeBox = false;
                ClientSize = new Size(minWidth, header.Height + Theme.S(8) + footer.Height);
            }
            placeButtons();

            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.C)
                    CopyOutput();
            };
            Shown += (s, e) =>
            {
                ActiveControl = closeButton;
                Activate();
            };
        }

        private enum StatusIcon { Check, Arrow, Warning }

        // Filled circle with a checkmark or an up arrow, or a filled triangle with an exclamation mark.
        private static void DrawStatusIcon(Graphics g, Rectangle r, StatusIcon icon, Palette p)
        {
            SmoothingMode oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float x = r.X, y = r.Y, s = r.Width;
            Color back = icon == StatusIcon.Check ? p.Success : icon == StatusIcon.Arrow ? p.AccentBack : p.Caution;
            Color fore = icon == StatusIcon.Check ? p.SuccessFore : icon == StatusIcon.Arrow ? p.AccentFore : p.CautionFore;

            using (var brush = new SolidBrush(back))
            {
                if (icon == StatusIcon.Warning)
                {
                    // Triangle with rounded corners: a thick round-joined outline over the fill.
                    var corners = new[]
                    {
                        new PointF(x + s * 0.5f, y + s * 0.08f),
                        new PointF(x + s * 0.95f, y + s * 0.88f),
                        new PointF(x + s * 0.05f, y + s * 0.88f)
                    };
                    g.FillPolygon(brush, corners);
                    using (var edge = new Pen(back, s * 0.1f) { LineJoin = LineJoin.Round })
                        g.DrawPolygon(edge, corners);
                }
                else
                {
                    g.FillEllipse(brush, x, y, s, s);
                }
            }

            using (var pen = new Pen(fore, Math.Max(2f, s * 0.09f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                if (icon == StatusIcon.Warning)
                {
                    float dot = Math.Max(2f, s * 0.11f);
                    g.DrawLine(pen, x + s * 0.5f, y + s * 0.38f, x + s * 0.5f, y + s * 0.6f);
                    using (var dotBrush = new SolidBrush(fore))
                        g.FillEllipse(dotBrush, x + s * 0.5f - dot / 2, y + s * 0.74f - dot / 2, dot, dot);
                }
                else if (icon == StatusIcon.Check)
                {
                    g.DrawLines(pen, new[]
                    {
                        new PointF(x + s * 0.28f, y + s * 0.52f),
                        new PointF(x + s * 0.44f, y + s * 0.67f),
                        new PointF(x + s * 0.73f, y + s * 0.36f)
                    });
                }
                else
                {
                    g.DrawLine(pen, x + s * 0.5f, y + s * 0.74f, x + s * 0.5f, y + s * 0.29f);
                    g.DrawLines(pen, new[]
                    {
                        new PointF(x + s * 0.31f, y + s * 0.47f),
                        new PointF(x + s * 0.5f, y + s * 0.28f),
                        new PointF(x + s * 0.69f, y + s * 0.47f)
                    });
                }
            }

            g.SmoothingMode = oldMode;
        }

        private void CopyOutput()
        {
            try { Clipboard.SetText(_raw); } catch { }
        }

        private static int Clamp(int value, int min, int max)
        {
            return Math.Max(min, Math.Min(max, value));
        }
    }

    // Makes WinGet download with WinINet ("network": { "downloader": "wininet" } in its settings.json).
    // The file allows comments, so edits are made as text insertions and the rest of the file is left as is.
    internal static class WingetSettings
    {
        private const string Indent = "    ";

        private static readonly Regex DownloaderValue = new Regex("\"downloader\"\\s*:\\s*\"([^\"]*)\"");
        private static readonly Regex NetworkObject = new Regex("\"network\"\\s*:\\s*\\{");

        public static void EnsureWinInetDownloader()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] folders =
            {
                Path.Combine(local, @"Packages\Microsoft.DesktopAppInstaller_8wekyb3d8bbwe\LocalState"),
                Path.Combine(local, @"Microsoft\WinGet\Settings")
            };

            foreach (string folder in folders)
            {
                try
                {
                    if (!Directory.Exists(folder))
                        continue;

                    string path = Path.Combine(folder, "settings.json");
                    string text = File.Exists(path) ? File.ReadAllText(path) : "";
                    string updated = SetWinInet(text);
                    if (updated != null && updated != text)
                        File.WriteAllText(path, updated, new UTF8Encoding(false));
                }
                catch { }
            }
        }

        // Returns the new file text, or null to leave the file alone.
        private static string SetWinInet(string text)
        {
            string masked = MaskComments(text);

            if (masked.Trim().Length == 0)
            {
                return "{" + "\n" +
                       Indent + "\"$schema\": \"https://aka.ms/winget-settings.schema.json\"," + "\n" +
                       Indent + "\"network\": {" + "\n" +
                       Indent + Indent + "\"downloader\": \"wininet\"" + "\n" +
                       Indent + "}" + "\n" +
                       "}" + "\n";
            }

            // Already has a downloader: set its value.
            Match downloader = DownloaderValue.Match(masked);
            if (downloader.Success)
            {
                Group value = downloader.Groups[1];
                if (value.Value == "wininet")
                    return null;
                return text.Substring(0, value.Index) + "wininet" + text.Substring(value.Index + value.Length);
            }
            if (masked.IndexOf("\"downloader\"", StringComparison.Ordinal) >= 0)
                return null;

            // Has a network section: add the downloader as its first entry.
            Match network = NetworkObject.Match(masked);
            if (network.Success)
            {
                int at = network.Index + network.Length;
                bool empty = NextSignificant(masked, at) == '}';
                string entry = "\n" + Indent + Indent + "\"downloader\": \"wininet\"" + (empty ? "\n" + Indent : ",");
                return text.Insert(at, entry);
            }
            if (masked.IndexOf("\"network\"", StringComparison.Ordinal) >= 0)
                return null;

            // No network section: add one after the last setting in the root object.
            int close = masked.LastIndexOf('}');
            if (close < 0 || masked.IndexOf('{') < 0)
                return null;

            int last = close - 1;
            while (last >= 0 && char.IsWhiteSpace(masked[last]))
                last--;
            if (last < 0)
                return null;

            bool needComma = masked[last] != '{' && masked[last] != ',';
            string block = (needComma ? "," : "") + "\n" +
                           Indent + "\"network\": {" + "\n" +
                           Indent + Indent + "\"downloader\": \"wininet\"" + "\n" +
                           Indent + "}" + (masked[last] == '{' ? "\n" : "");
            return text.Insert(last + 1, block);
        }

        private static char NextSignificant(string text, int from)
        {
            for (int i = from; i < text.Length; i++)
            {
                if (!char.IsWhiteSpace(text[i]))
                    return text[i];
            }
            return '\0';
        }

        // Same text with // and /* */ comments replaced by spaces, so positions still line up.
        private static string MaskComments(string text)
        {
            var sb = new StringBuilder(text);
            bool inString = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inString)
                {
                    if (c == '\\')
                        i++;
                    else if (c == '"')
                        inString = false;
                    continue;
                }

                if (c == '"')
                {
                    inString = true;
                }
                else if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
                {
                    while (i < text.Length && text[i] != '\n')
                        sb[i++] = ' ';
                    i--;
                }
                else if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
                {
                    int end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    end = end < 0 ? text.Length : end + 2;
                    for (; i < end; i++)
                    {
                        if (text[i] != '\n' && text[i] != '\r')
                            sb[i] = ' ';
                    }
                    i--;
                }
            }
            return sb.ToString();
        }
    }

    internal sealed class TrayApp : ApplicationContext
    {
        private const string AppName = "EZWinGet";
        private const string IconResource = "EZWinGet.EZ.ico";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string RunAtStartupText = "Run at Startup";
        private const string RemoveFromStartupText = "Remove from Startup";
        private const int CheckTimeoutMs = 5 * 60 * 1000;
        private const int ErrorCancelled = 1223;
        internal const string NoUpdatesText = "No updates found.";

        private const string CheckArgs = "upgrade --include-unknown --accept-source-agreements";
        private const string TitleScript = "$host.UI.RawUI.WindowTitle = 'EZWinGet'; ";
        private const string InstallScript = TitleScript +
            "winget upgrade --all -h --include-unknown --accept-package-agreements --accept-source-agreements; pause";

        private const string ConsoleScript = TitleScript +
            "Set-Location C:\\; function prompt { $PWD.Drive.Name + ':\\> ' }; winget";

        // Sets the console window's title-bar icon to EZWinGet's. {0} is the quoted EXE path.
        // Has no effect when Windows Terminal hosts the console. The icon is kept in a global
        // variable so its handle stays valid while the window is open.
        private const string ConsoleIconScript =
            "try {{ Add-Type -AssemblyName System.Drawing; " +
            "Add-Type -Namespace EZWinGet -Name Win -MemberDefinition '" +
            "[DllImport(\"kernel32.dll\")] public static extern IntPtr GetConsoleWindow(); " +
            "[DllImport(\"user32.dll\")] public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);'; " +
            "$global:EZWinGetIcon = [System.Drawing.Icon]::ExtractAssociatedIcon({0}); " +
            "$ezHwnd = [EZWinGet.Win]::GetConsoleWindow(); " +
            "[void][EZWinGet.Win]::SendMessage($ezHwnd, 0x80, [IntPtr]0, $global:EZWinGetIcon.Handle); " +
            "[void][EZWinGet.Win]::SendMessage($ezHwnd, 0x80, [IntPtr]1, $global:EZWinGetIcon.Handle); " +
            "Remove-Variable ezHwnd }} catch {{ }}; ";

        private const string ListScript =
            "$host.UI.RawUI.WindowTitle = 'EZWinGet - Block / UnBlock Upgrade'; Clear-Host; " +
            "Write-Host '=== Installed Apps ===' -ForegroundColor Cyan; winget list; Write-Host ''; " +
            "Write-Host '=== Blocked Apps ===' -ForegroundColor Cyan; winget pin list; Write-Host ''; " +
            "Write-Host 'Use the popup window to Block or Unblock apps.' -ForegroundColor Yellow";

        private static readonly Regex EscapeCodes = new Regex(@"\x1B\[[0-9;?]*[A-Za-z]");

        // WinGet already leaves pinned apps out of the list; this hides its "N package(s) have pins..." summary too.
        private static readonly Regex PinnedSummary = new Regex(@"^\d+ package\(s\) have pins that prevent upgrade", RegexOptions.IgnoreCase);

        private readonly Settings _settings;
        private readonly Control _ui;
        private static byte[] _iconData;
        private static byte[] _negativeIconData;

        private const int BlinkMs = 250;

        private Icon _trayIcon;
        private Icon _formIcon;
        private Icon _blankIcon;
        private bool _taskbarLight;
        private bool _appDark;
        private readonly NotifyIcon _tray;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly System.Windows.Forms.Timer _blinkTimer;

        private Form _upgradePopup;
        private Form _pinDialog;
        private Process _listConsole;
        private bool _checking;

        public TrayApp()
        {
            _settings = Settings.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "EZWinGet.ini"));

            _ui = new Control();
            IntPtr forceHandle = _ui.Handle;

            _taskbarLight = Theme.IsTaskbarLight();
            _appDark = Theme.IsSystemDarkMode();
            _trayIcon = LoadIcon(SystemInformation.SmallIconSize, _taskbarLight);
            _formIcon = LoadIcon(Size.Empty, !_appDark);

            var menu = new ContextMenuStrip();
            menu.Items.Add("Check for Upgrades Now", null, (s, e) => CheckUpgrades());
            menu.Items.Add("Install Upgrades", null, (s, e) => InstallUpgrades());
            if (_settings.ShowBlockUnblockOption)
                menu.Items.Add("Block/UnBlock Upgrade", null, (s, e) => ShowPinDialog());
            ToolStripItem startupItem = null;
            if (_settings.ShowAutostartChange)
                startupItem = menu.Items.Add(RunAtStartupText, null, (s, e) => ToggleAutoStart());
            if (_settings.ShowWinGetConsoleOption)
                menu.Items.Add("Open WinGet Console", null, (s, e) => OpenWinGetConsole());
            if (_settings.ShowExitOption)
                menu.Items.Add("Exit", null, (s, e) => ExitThread());
            Theme.Apply(menu);
            menu.ItemClicked += (s, e) => BlinkTray();
            menu.Opening += (s, e) =>
            {
                if (startupItem != null)
                    startupItem.Text = IsAutoStartEnabled() ? RemoveFromStartupText : RunAtStartupText;
                Theme.Apply(menu);
            };

            string version = Application.ProductVersion;
            _tray = new NotifyIcon
            {
                Icon = _trayIcon,
                Text = string.IsNullOrEmpty(version) ? AppName : AppName + " " + version,
                ContextMenuStrip = menu,
                Visible = true
            };

            // Briefly hides the tray icon, then restores it: one blink on left click.
            _blinkTimer = new System.Windows.Forms.Timer { Interval = BlinkMs };
            _blinkTimer.Tick += (s, e) =>
            {
                _blinkTimer.Stop();
                _tray.Icon = _trayIcon;
            };

            // Left click or double-click checks for upgrades. A double-click raises one MouseClick
            // plus a MouseDoubleClick, so handling MouseClick alone covers both with a single check.
            _tray.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    BlinkTray();
                    CheckUpgrades();
                }
            };

            if (_settings.UpdateIntervalHours > 0)
            {
                _timer = new System.Windows.Forms.Timer { Interval = _settings.UpdateIntervalHours * 60 * 60 * 1000 };
                _timer.Tick += (s, e) => CheckUpgrades();
                _timer.Start();
            }

            if (_settings.CheckUpdatesOnUnlock)
                SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            if (_settings.EnableAutostartOnLaunch && !IsAutoStartEnabled())
                SetAutoStart(true);

            WingetSettings.EnsureWinInetDownloader();

            _ui.BeginInvoke(new Action(CheckUpgrades));
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            if (_timer != null)
                _timer.Dispose();
            _blinkTimer.Dispose();
            CloseForm(_upgradePopup);
            CloseForm(_pinDialog);
            KillListConsole();
            _tray.Visible = false;
            _tray.Dispose();
            if (_blankIcon != null)
                _blankIcon.Dispose();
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

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General)
                return;
            try { _ui.BeginInvoke(new Action(RefreshIcons)); }
            catch (InvalidOperationException) { }
        }

        // Swaps between the normal and negative icon when Windows switches light/dark mode.
        // Windows raises this event for many unrelated settings, so icons are reloaded only
        // when the light/dark mode actually changed.
        private void RefreshIcons()
        {
            bool taskbarLight = Theme.IsTaskbarLight();
            bool appDark = Theme.IsSystemDarkMode();

            if (taskbarLight != _taskbarLight)
            {
                _taskbarLight = taskbarLight;
                Icon oldTray = _trayIcon;
                _trayIcon = LoadIcon(SystemInformation.SmallIconSize, taskbarLight);
                if (!_blinkTimer.Enabled)
                    _tray.Icon = _trayIcon;

                if (oldTray != null && !ReferenceEquals(oldTray, SystemIcons.Application))
                    oldTray.Dispose();
            }

            if (appDark != _appDark)
            {
                _appDark = appDark;
                _formIcon = LoadIcon(Size.Empty, !appDark);

                if (_upgradePopup != null && !_upgradePopup.IsDisposed)
                    _upgradePopup.Icon = _formIcon;
                if (_pinDialog != null && !_pinDialog.IsDisposed)
                    _pinDialog.Icon = _formIcon;
            }
        }

        private void BlinkTray()
        {
            if (_blankIcon == null)
                _blankIcon = CreateBlankIcon(SystemInformation.SmallIconSize);
            if (_blankIcon == null)
                return;

            _blinkTimer.Stop();
            _tray.Icon = _blankIcon;
            _blinkTimer.Start();
        }

        // A fully transparent icon, built in memory as a one-image 32-bit .ico.
        private static Icon CreateBlankIcon(Size size)
        {
            try
            {
                int w = size.Width, h = size.Height;
                int maskStride = (w + 31) / 32 * 4;
                int imageSize = 40 + w * h * 4 + maskStride * h;

                using (var stream = new MemoryStream())
                using (var writer = new BinaryWriter(stream))
                {
                    // ICONDIR and one ICONDIRENTRY.
                    writer.Write((ushort)0);
                    writer.Write((ushort)1);
                    writer.Write((ushort)1);
                    writer.Write((byte)(w >= 256 ? 0 : w));
                    writer.Write((byte)(h >= 256 ? 0 : h));
                    writer.Write((byte)0);
                    writer.Write((byte)0);
                    writer.Write((ushort)1);
                    writer.Write((ushort)32);
                    writer.Write(imageSize);
                    writer.Write(6 + 16);

                    // BITMAPINFOHEADER (height doubled for the AND mask).
                    writer.Write(40);
                    writer.Write(w);
                    writer.Write(h * 2);
                    writer.Write((ushort)1);
                    writer.Write((ushort)32);
                    writer.Write(0);
                    writer.Write(0);
                    writer.Write(0);
                    writer.Write(0);
                    writer.Write(0);
                    writer.Write(0);

                    // All pixels transparent, AND mask all set.
                    writer.Write(new byte[w * h * 4]);
                    var mask = new byte[maskStride * h];
                    for (int i = 0; i < mask.Length; i++)
                        mask[i] = 0xFF;
                    writer.Write(mask);

                    writer.Flush();
                    stream.Position = 0;
                    return new Icon(stream, size);
                }
            }
            catch
            {
                return null;
            }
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
                if (spinner || progressBar || PinnedSummary.IsMatch(trimmed) || (trimmed.Length == 0 && kept.Count == 0))
                    continue;

                kept.Add(line);
            }

            while (kept.Count > 0 && kept[kept.Count - 1].Trim().Length == 0)
                kept.RemoveAt(kept.Count - 1);

            string text = string.Join("\r\n", kept);
            if (text.Length == 0)
                return "No output from WinGet.";
            string trimmedText = text.Trim();
            if (trimmedText == "No installed package found matching input criteria." ||
                trimmedText == "No packages need an update.")
                return NoUpdatesText;
            return text;
        }

        private void ShowUpgradePopup(string text)
        {
            CloseForm(_upgradePopup);

            var form = new UpgradeWindow(text, _formIcon, InstallUpgrades);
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
            StartAndForget(WithConsoleIcon(InstallScript), false);
        }

        private void OpenWinGetConsole()
        {
            StartAndForget(WithConsoleIcon(ConsoleScript), true);
        }

        private static string WithConsoleIcon(string script)
        {
            return string.Format(ConsoleIconScript, PsQuote(Application.ExecutablePath)) + script;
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

        // negative = inverted colors (black badge) for light backgrounds.
        internal static Icon LoadIcon(Size size, bool negative)
        {
            try
            {
                byte[] data = GetIconData(negative);
                if (data != null)
                {
                    using (var stream = new MemoryStream(data))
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

        private static byte[] GetIconData(bool negative)
        {
            if (_iconData == null)
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(IconResource))
                {
                    if (stream == null)
                        return null;
                    using (var copy = new MemoryStream())
                    {
                        stream.CopyTo(copy);
                        _iconData = copy.ToArray();
                    }
                }
            }

            if (!negative)
                return _iconData;
            if (_negativeIconData == null)
                _negativeIconData = InvertIco(_iconData);
            return _negativeIconData;
        }

        // Rebuilds the .ico with every image's colors inverted, keeping transparency.
        private static byte[] InvertIco(byte[] ico)
        {
            int count = BitConverter.ToUInt16(ico, 4);
            var images = new List<byte[]>();
            for (int i = 0; i < count; i++)
            {
                int entry = 6 + 16 * i;
                int size = BitConverter.ToInt32(ico, entry + 8);
                int offset = BitConverter.ToInt32(ico, entry + 12);
                var image = new byte[size];
                Buffer.BlockCopy(ico, offset, image, 0, size);
                bool png = size > 8 && image[0] == 0x89 && image[1] == 0x50 && image[2] == 0x4E && image[3] == 0x47;
                images.Add(png ? InvertPng(image) : InvertDib(image));
            }

            using (var output = new MemoryStream())
            {
                output.Write(ico, 0, 6);
                int dataOffset = 6 + 16 * count;
                for (int i = 0; i < count; i++)
                {
                    output.Write(ico, 6 + 16 * i, 8);
                    output.Write(BitConverter.GetBytes(images[i].Length), 0, 4);
                    output.Write(BitConverter.GetBytes(dataOffset), 0, 4);
                    dataOffset += images[i].Length;
                }
                foreach (byte[] image in images)
                    output.Write(image, 0, image.Length);
                return output.ToArray();
            }
        }

        private static byte[] InvertDib(byte[] dib)
        {
            int headerSize = BitConverter.ToInt32(dib, 0);
            int width = BitConverter.ToInt32(dib, 4);
            int height = BitConverter.ToInt32(dib, 8) / 2;
            int bpp = BitConverter.ToUInt16(dib, 14);
            if (bpp != 32)
                return dib;

            int end = Math.Min(dib.Length, headerSize + width * height * 4);
            for (int i = headerSize; i + 3 < end; i += 4)
            {
                dib[i] = (byte)(255 - dib[i]);
                dib[i + 1] = (byte)(255 - dib[i + 1]);
                dib[i + 2] = (byte)(255 - dib[i + 2]);
            }
            return dib;
        }

        private static byte[] InvertPng(byte[] png)
        {
            using (var input = new MemoryStream(png))
            using (var source = new Bitmap(input))
            using (var bitmap = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.DrawImage(source, 0, 0, source.Width, source.Height);
                }

                var rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
                BitmapData data = bitmap.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                try
                {
                    var pixels = new byte[data.Stride * data.Height];
                    Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                    for (int i = 0; i + 3 < pixels.Length; i += 4)
                    {
                        pixels[i] = (byte)(255 - pixels[i]);
                        pixels[i + 1] = (byte)(255 - pixels[i + 1]);
                        pixels[i + 2] = (byte)(255 - pixels[i + 2]);
                    }
                    Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
                }
                finally
                {
                    bitmap.UnlockBits(data);
                }

                using (var output = new MemoryStream())
                {
                    bitmap.Save(output, ImageFormat.Png);
                    return output.ToArray();
                }
            }
        }

        // Startup is on when the HKCU Run value exists and Task Manager hasn't disabled it.
        // Task Manager marks a disabled entry in StartupApproved\Run with an odd first byte (02 = on, 03 = off).
        private static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(RunKeyPath))
                {
                    if (run == null || run.GetValue(AppName) == null)
                        return false;
                }
                using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(ApprovedKeyPath))
                {
                    byte[] state = approved == null ? null : approved.GetValue(AppName) as byte[];
                    return state == null || state.Length == 0 || (state[0] & 1) == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private void ToggleAutoStart()
        {
            if (!SetAutoStart(!IsAutoStartEnabled()))
                ShowError("Couldn't change startup setting.");
        }

        private static bool SetAutoStart(bool enable)
        {
            try
            {
                using (RegistryKey run = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (enable)
                        run.SetValue(AppName, "\"" + Application.ExecutablePath + "\"");
                    else
                        run.DeleteValue(AppName, false);
                }

                // Clear any Task Manager on/off mark so the Run value alone decides.
                using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(ApprovedKeyPath, true))
                {
                    if (approved != null)
                        approved.DeleteValue(AppName, false);
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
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
