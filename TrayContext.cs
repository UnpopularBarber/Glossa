using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using static Glossa.UiText;

namespace Glossa;

/// <summary>Εικονίδιο στο tray (δείχνει κι αυτό την τρέχουσα γλώσσα) και μενού ρυθμίσεων.</summary>
internal sealed class TrayContext : ApplicationContext
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "Glossa";

    private GlossaSettings _settings;
    private LanguageIndicator _indicator;
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _enabledItem;
    private readonly ToolStripMenuItem _alwaysItem;
    private readonly ToolStripMenuItem _onChangeItem;
    private readonly ToolStripMenuItem _sizeMenu;
    private readonly ToolStripMenuItem _startupItem;
    private readonly Dictionary<string, Icon> _iconCache = new();

    private static (string Name, int Size)[] Sizes =>
    [
        (T("Μικρό", "Small"), 22),
        (T("Μεσαίο", "Medium"), 28),
        (T("Μεγάλο", "Large"), 38),
        (T("Πολύ μεγάλο", "Extra large"), 50),
    ];

    public TrayContext()
    {
        _settings = GlossaSettings.Load();
        Configure(_settings.UiLanguage);

        _enabledItem = new ToolStripMenuItem(T("Ένδειξη ενεργή", "Indicator on"), null, (_, _) => ToggleEnabled());
        _alwaysItem = new ToolStripMenuItem(T("Πάντα δίπλα στον κέρσορα", "Always next to the cursor"), null, (_, _) => SetMode("Always"));
        _onChangeItem = new ToolStripMenuItem(T("Μόνο για λίγο, όταν αλλάζει η γλώσσα", "Briefly, when the language changes"), null, (_, _) => SetMode("OnChange"));
        _sizeMenu = new ToolStripMenuItem(T("Μέγεθος", "Size"));
        foreach (var (name, size) in Sizes)
        {
            var item = new ToolStripMenuItem(name) { Tag = size };
            item.Click += (_, _) => SetSize(size);
            _sizeMenu.DropDownItems.Add(item);
        }
        _startupItem = new ToolStripMenuItem(T("Εκκίνηση με τα Windows", "Start with Windows"), null, (_, _) => ToggleStartup());

        var showMenu = new ToolStripMenuItem(T("Εμφάνιση", "Show"));
        showMenu.DropDownItems.Add(_alwaysItem);
        showMenu.DropDownItems.Add(_onChangeItem);

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem(T("Glossa — ένδειξη γλώσσας", "Glossa — keyboard language indicator")) { Enabled = false });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_enabledItem);
        menu.Items.Add(showMenu);
        menu.Items.Add(_sizeMenu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(T("Ρυθμίσεις (settings.json)…", "Settings (settings.json)…"), null, (_, _) => OpenSettings()));
        menu.Items.Add(new ToolStripMenuItem(T("Επαναφόρτωση ρυθμίσεων", "Reload settings"), null, (_, _) => ReloadSettings()));
        menu.Items.Add(_startupItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(T("Έξοδος", "Exit"), null, (_, _) => ExitThread()));
        menu.Opening += (_, _) => UpdateMenu();

        _tray = new NotifyIcon
        {
            Icon = LoadAppIcon(),
            Text = T("Glossa — ένδειξη γλώσσας", "Glossa — keyboard language indicator"),
            ContextMenuStrip = menu,
            Visible = true,
        };
        // Αριστερό κλικ: ενεργοποίηση / απενεργοποίηση.
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                ToggleEnabled();
        };

        _indicator = CreateIndicator();
    }

    private LanguageIndicator CreateIndicator()
    {
        var indicator = new LanguageIndicator(_settings);
        indicator.LanguageChanged += OnLanguageChanged;
        if (_settings.Enabled)
            indicator.Start();
        return indicator;
    }

    private void OnLanguageChanged(string label, Color color)
    {
        if (!_iconCache.TryGetValue(label, out var icon))
        {
            icon = MakeTrayIcon(label, color);
            _iconCache[label] = icon;
        }
        _tray.Icon = icon;
        _tray.Text = $"Glossa — {T("γλώσσα", "language")}: {label}";
    }

    // ------------------------------------------------------------- μενού

    private void UpdateMenu()
    {
        _enabledItem.Checked = _settings.Enabled;
        var onChange = string.Equals(_settings.Mode, "OnChange", StringComparison.OrdinalIgnoreCase);
        _alwaysItem.Checked = !onChange;
        _onChangeItem.Checked = onChange;
        foreach (ToolStripMenuItem item in _sizeMenu.DropDownItems)
            item.Checked = item.Tag is int size && size == _settings.Size;
        _startupItem.Checked = IsStartupEnabled();
    }

    private void ToggleEnabled()
    {
        _settings.Enabled = !_settings.Enabled;
        _settings.Save();
        if (_settings.Enabled)
            _indicator.Start();
        else
            _indicator.Stop();
    }

    private void SetMode(string mode)
    {
        _settings.Mode = mode;
        _settings.Save();
    }

    private void SetSize(int size)
    {
        _settings.Size = size;
        _settings.Save();
        _indicator.ApplySettings();
    }

    private void OpenSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{GlossaSettings.SettingsFile}\"") { UseShellExecute = true });
            _tray.ShowBalloonTip(4000, "Glossa", T("Μετά τις αλλαγές: μενού → «Επαναφόρτωση ρυθμίσεων».", "After editing: menu → “Reload settings”."), ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            Log.Write(ex, "open settings");
        }
    }

    private void ReloadSettings()
    {
        _indicator.Stop();
        _indicator.Dispose();
        _settings = GlossaSettings.Load();
        Configure(_settings.UiLanguage);
        foreach (var icon in _iconCache.Values)
            icon.Dispose();
        _iconCache.Clear();
        _indicator = CreateIndicator();
    }

    private static bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(RunValueName) is string;
    }

    private static void ToggleStartup()
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (IsStartupEnabled())
            key.DeleteValue(RunValueName, throwOnMissingValue: false);
        else
            key.SetValue(RunValueName, $"\"{Application.ExecutablePath}\"");
    }

    // ------------------------------------------------------------- εικονίδια

    private static Icon LoadAppIcon()
    {
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application; }
        catch { return SystemIcons.Application; }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    /// <summary>Εικονίδιο tray με την τρέχουσα γλώσσα («ΕΛ» σε μπλε, «EN» σε κόκκινο).</summary>
    private static Icon MakeTrayIcon(string label, Color color)
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            using var path = new GraphicsPath();
            const float r = 7, d = r * 2;
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(size - 1 - d, 0, d, d, 270, 90);
            path.AddArc(size - 1 - d, size - 1 - d, d, d, 0, 90);
            path.AddArc(0, size - 1 - d, d, d, 90, 90);
            path.CloseFigure();
            using (var fill = new SolidBrush(color))
                g.FillPath(fill, path);

            using var font = new Font("Segoe UI", label.Length > 2 ? 11f : 15f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var white = new SolidBrush(Color.White);
            using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(label, font, white, new RectangleF(0, 1, size, size), fmt);
        }

        var handle = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(handle).Clone();
        DestroyIcon(handle);
        return icon;
    }

    // ------------------------------------------------------------- κλείσιμο

    protected override void ExitThreadCore()
    {
        _tray.Visible = false;
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _indicator.Dispose();
            _tray.Dispose();
            foreach (var icon in _iconCache.Values)
                icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
