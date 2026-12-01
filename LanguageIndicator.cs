using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using Accessibility;

namespace Glossa;

/// <summary>
/// Μεγάλη ένδειξη γλώσσας πληκτρολογίου («ΕΛ» / «EN») που ακολουθεί τον κέρσορα κειμένου
/// σε όποιο πρόγραμμα γράφετε (Word, Outlook, browser…). Δεν παίρνει ποτέ την εστίαση και τα κλικ περνούν «μέσα» της.
/// Όταν αλλάζει η γλώσσα, μεγαλώνει για λίγο ώστε να το προσέξετε.
/// </summary>
internal sealed class LanguageIndicator : Form
{
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TRANSPARENT = 0x00000020; // τα κλικ περνούν στο παράθυρο από κάτω
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint OBJID_CARET = 0xFFFFFFF8;

    private static readonly Guid IID_IAccessible = new("618736E0-3C3D-11CF-810C-00AA00389B71");
    private static readonly TimeSpan PulseDuration = TimeSpan.FromMilliseconds(900);

    private readonly GlossaSettings _settings;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 120 };
    private readonly int _ownProcessId = Environment.ProcessId;

    private ushort _lastLang;
    private string _label = "";
    private Color _color = Color.Gray;
    private DateTime _pulseUntil = DateTime.MinValue;
    private Size _currentSize;
    private IntPtr _lastForeground;
    private DateTime _visibleUntil = DateTime.MinValue;

    /// <summary>Η γλώσσα άλλαξε: ετικέτα ("ΕΛ"/"EN") και χρώμα, για το εικονίδιο του tray.</summary>
    public event Action<string, Color>? LanguageChanged;

    public LanguageIndicator(GlossaSettings settings)
    {
        _settings = settings;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        BackColor = Color.Black;
        Opacity = Math.Clamp(settings.Opacity, 0.3, 1.0);

        _timer.Tick += (_, _) => Tick();
    }

    public void Start() => _timer.Start();

    public void Stop()
    {
        _timer.Stop();
        Hide();
    }

    // ------------------------------------------------------------- χωρίς εστίαση, «διάφανο» στα κλικ

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT;
            return cp;
        }
    }

    // ------------------------------------------------------------- κύριος βρόχος

    private void Tick()
    {
        try
        {
            var foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero)
            {
                Hide();
                return;
            }

            var threadId = GetWindowThreadProcessId(foreground, out var processId);
            if (processId == _ownProcessId)
            {
                Hide();
                return;
            }

            if (!TryGetCaret(threadId, foreground, out var caret, out var caretWindow))
            {
                Hide();
                return;
            }

            // Γλώσσα πληκτρολογίου του προγράμματος όπου γράφετε (όχι η δική μας).
            var lang = (ushort)((long)GetKeyboardLayout(threadId) & 0xFFFF);
            if (lang != _lastLang)
            {
                var first = _lastLang == 0;
                _lastLang = lang;
                (_label, _color) = Describe(lang);
                if (!first)
                    _pulseUntil = DateTime.Now + PulseDuration;
                _visibleUntil = DateTime.Now + TimeSpan.FromSeconds(_settings.OnChangeSeconds);
                Invalidate();
                LanguageChanged?.Invoke(_label, _color);
            }

            // Λειτουργία "OnChange": ορατή μόνο για λίγο μετά από αλλαγή γλώσσας ή παραθύρου.
            if (foreground != _lastForeground)
            {
                _lastForeground = foreground;
                _visibleUntil = DateTime.Now + TimeSpan.FromSeconds(_settings.OnChangeSeconds);
            }
            if (string.Equals(_settings.Mode, "OnChange", StringComparison.OrdinalIgnoreCase) && DateTime.Now > _visibleUntil)
            {
                Hide();
                return;
            }

            // Μέγεθος: προσαρμογή στην κλίμακα της οθόνης (π.χ. 125%, 150%) και «παλμός» στην αλλαγή.
            var dpi = GetDpiForWindow(caretWindow);
            var scale = (dpi > 0 ? dpi : 96) / 96f;
            var pulse = DateTime.Now < _pulseUntil ? 1.6f : 1f;
            var height = (int)(Math.Clamp(_settings.Size, 14, 120) * scale * pulse);
            // Πλάτος ανάλογα με το μήκος της ετικέτας (π.χ. "EN" ή "ENG").
            var width = (int)(height * (0.55f + 0.5f * Math.Max(2, _label.Length)));
            var size = new Size(width, height);
            if (size != _currentSize)
            {
                _currentSize = size;
                ClientSize = size;
                using var path = RoundedRect(new RectangleF(0, 0, size.Width, size.Height), size.Height * 0.3f);
                Region = new Region(path);
                Invalidate();
            }

            // Θέση: κάτω δεξιά από τον κέρσορα, πάντα μέσα στην οθόνη.
            var x = caret.Right + (int)(_settings.OffsetX * scale);
            var y = caret.Bottom + (int)(_settings.OffsetY * scale);
            var area = Screen.FromPoint(caret.Location).WorkingArea;
            if (x + size.Width > area.Right) x = caret.Left - size.Width - 4;
            if (y + size.Height > area.Bottom) y = caret.Top - size.Height - 4;
            x = Math.Max(area.Left, x);
            y = Math.Max(area.Top, y);

            var location = new Point(x, y);
            if (Location != location)
                Location = location;

            if (!Visible)
                Show();
        }
        catch (Exception ex)
        {
            Log.Write(ex, "language indicator");
            Hide();
        }
    }

    // ------------------------------------------------------------- εύρεση κέρσορα

    /// <summary>Θέση του κέρσορα κειμένου σε συντεταγμένες οθόνης.</summary>
    private static bool TryGetCaret(uint threadId, IntPtr foreground, out Rectangle caret, out IntPtr window)
    {
        caret = Rectangle.Empty;
        window = foreground;

        // 1. Ο κλασικός κέρσορας των Windows (Σημειωματάριο, Word, τα περισσότερα προγράμματα).
        var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        if (GetGUIThreadInfo(threadId, ref info))
        {
            if (info.hwndCaret != IntPtr.Zero && info.rcCaret.Bottom > info.rcCaret.Top)
            {
                var pt = new POINT { X = info.rcCaret.Left, Y = info.rcCaret.Top };
                if (ClientToScreen(info.hwndCaret, ref pt))
                {
                    caret = new Rectangle(pt.X, pt.Y,
                        Math.Max(1, info.rcCaret.Right - info.rcCaret.Left),
                        info.rcCaret.Bottom - info.rcCaret.Top);
                    window = info.hwndCaret;
                    return true;
                }
            }

            if (info.hwndFocus != IntPtr.Zero)
                window = info.hwndFocus;
        }

        // 2. Μέσω προσβασιμότητας (Chrome, Edge, νεότερα προγράμματα).
        try
        {
            var iid = IID_IAccessible;
            if (AccessibleObjectFromWindow(window, OBJID_CARET, ref iid, out var obj) == 0 && obj is IAccessible acc)
            {
                acc.accLocation(out var left, out var top, out var width, out var height, 0);
                Marshal.ReleaseComObject(acc);
                if (height > 0 && (left != 0 || top != 0))
                {
                    caret = new Rectangle(left, top, Math.Max(1, width), height);
                    return true;
                }
            }
        }
        catch
        {
            // Το πρόγραμμα δεν δίνει πληροφορίες για τον κέρσορα: απλώς δεν εμφανίζουμε ένδειξη.
        }

        return false;
    }

    /// <summary>
    /// Ετικέτα και χρώμα για τη γλώσσα, από τη ρύθμιση "Languages".
    /// Ψάχνει πρώτα τον πλήρη κωδικό (π.χ. "en-GB") και μετά τον βασικό ("en").
    /// Αν η γλώσσα δεν υπάρχει στις ρυθμίσεις: ο διεθνής κωδικός της (π.χ. "NL") με το OtherColor.
    /// </summary>
    private (string Label, Color Color) Describe(ushort langId)
    {
        CultureInfo? culture = null;
        try { culture = new CultureInfo(langId); }
        catch (CultureNotFoundException) { }

        var other = GlossaSettings.ParseColor(_settings.OtherColor, Color.FromArgb(90, 90, 90));
        if (culture is null)
            return ("??", other);

        var style = _settings.FindLanguage(culture.Name) ?? _settings.FindLanguage(culture.TwoLetterISOLanguageName);
        if (style is null)
            return (culture.TwoLetterISOLanguageName.ToUpperInvariant(), other);

        var label = string.IsNullOrWhiteSpace(style.Label)
            ? culture.TwoLetterISOLanguageName.ToUpperInvariant()
            : style.Label.Trim();
        return (label, GlossaSettings.ParseColor(style.Color, other));
    }

    /// <summary>Εφαρμογή νέων ρυθμίσεων (μέγεθος, χρώματα) χωρίς επανεκκίνηση.</summary>
    public void ApplySettings()
    {
        _lastLang = 0;
        _currentSize = Size.Empty;
        Opacity = Math.Clamp(_settings.Opacity, 0.3, 1.0);
    }

    // ------------------------------------------------------------- σχεδίαση

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        var rect = new RectangleF(0, 0, ClientSize.Width, ClientSize.Height);
        g.Clear(_color);
        using (var path = RoundedRect(RectangleF.Inflate(rect, -1, -1), rect.Height * 0.3f))
        using (var rim = new Pen(Color.FromArgb(220, 255, 255, 255), Math.Max(1.5f, rect.Height / 16f)))
            g.DrawPath(rim, path);

        using var font = new Font("Segoe UI", rect.Height * 0.55f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var white = new SolidBrush(Color.White);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(_label, font, white, rect, fmt);
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _timer.Dispose();
        base.Dispose(disposing);
    }

    // ------------------------------------------------------------- Win32

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct GUITHREADINFO
    {
        public int cbSize;
        public int flags;
        public IntPtr hwndActive;
        public IntPtr hwndFocus;
        public IntPtr hwndCapture;
        public IntPtr hwndMenuOwner;
        public IntPtr hwndMoveSize;
        public IntPtr hwndCaret;
        public RECT rcCaret;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int processId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint threadId);

    [DllImport("user32.dll")]
    private static extern bool GetGUIThreadInfo(uint threadId, ref GUITHREADINFO info);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(
        IntPtr hwnd, uint id, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object ppvObject);
}
