using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace Glossa;

/// <summary>Ρυθμίσεις, από το settings.json δίπλα στο .exe (δημιουργείται αυτόματα).</summary>
internal sealed class GlossaSettings
{
    /// <summary>Ενεργή η ένδειξη.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>"Always": πάντα δίπλα στον κέρσορα. "OnChange": μόνο για λίγο μετά από αλλαγή γλώσσας ή παραθύρου.</summary>
    public string Mode { get; set; } = "Always";

    /// <summary>Πόσα δευτερόλεπτα μένει ορατή στη λειτουργία "OnChange".</summary>
    public double OnChangeSeconds { get; set; } = 2.5;

    /// <summary>Ύψος της ένδειξης σε pixels (σε κλίμακα 100%).</summary>
    public int Size { get; set; } = 28;

    /// <summary>Απόσταση από τον κέρσορα (δεξιά / κάτω), σε pixels.</summary>
    public int OffsetX { get; set; } = 3;
    public int OffsetY { get; set; } = 4;

    /// <summary>
    /// Ετικέτα και χρώμα ανά γλώσσα. Κλειδί: κωδικός γλώσσας ("en", "de", "fr"…)
    /// ή πλήρης κωδικός για παραλλαγή ("en-GB", "fr-CA"). Προσθέστε ή αλλάξτε ελεύθερα.
    /// </summary>
    public Dictionary<string, LanguageStyle> Languages { get; set; } = new()
    {
        ["en"] = new("EN", "#CD3719"), // red
        ["el"] = new("ΕΛ", "#005CC8"), // blue
        ["de"] = new("DE", "#2E7D32"), // green
        ["fr"] = new("FR", "#6A1B9A"), // purple
        ["es"] = new("ES", "#E08A00"), // orange
        ["it"] = new("IT", "#00838F"), // teal
        ["pt"] = new("PT", "#AD1457"), // magenta
        ["nl"] = new("NL", "#EF6C00"), // dark orange
        ["ru"] = new("RU", "#283593"), // indigo
        ["uk"] = new("UA", "#1565C0"), // blue
        ["pl"] = new("PL", "#C62828"), // dark red
        ["tr"] = new("TR", "#B71C1C"), // crimson
    };

    /// <summary>Χρώμα για γλώσσες που δεν υπάρχουν στο Languages.</summary>
    public string OtherColor { get; set; } = "#5A5A5A";

    /// <summary>Γλώσσα του μενού: "auto" (όπως τα Windows), "el" ή "en".</summary>
    public string UiLanguage { get; set; } = "auto";

    public LanguageStyle? FindLanguage(string code) =>
        Languages.FirstOrDefault(kv => string.Equals(kv.Key, code, StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>Διαφάνεια 0.3–1.</summary>
    public double Opacity { get; set; } = 0.93;

    // ------------------------------------------------------------------

    public static string SettingsFile => Path.Combine(AppContext.BaseDirectory, "settings.json");
    public static string LogFile => Path.Combine(AppContext.BaseDirectory, "glossa.log");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public static GlossaSettings Load()
    {
        GlossaSettings settings;
        try
        {
            settings = File.Exists(SettingsFile)
                ? JsonSerializer.Deserialize<GlossaSettings>(File.ReadAllText(SettingsFile), JsonOptions) ?? new()
                : new();
        }
        catch (Exception ex)
        {
            Log.Write(ex, "settings.json");
            settings = new();
        }

        settings.Save(); // ώστε το αρχείο να περιέχει όλες τις ρυθμίσεις
        return settings;
    }

    public void Save()
    {
        try { File.WriteAllText(SettingsFile, JsonSerializer.Serialize(this, JsonOptions)); }
        catch (Exception ex) { Log.Write(ex, "save settings"); }
    }

    public static Color ParseColor(string value, Color fallback)
    {
        try { return ColorTranslator.FromHtml(value); }
        catch { return fallback; }
    }
}

/// <summary>Πώς εμφανίζεται μία γλώσσα.</summary>
internal sealed class LanguageStyle
{
    public LanguageStyle() { }

    public LanguageStyle(string label, string color)
    {
        Label = label;
        Color = color;
    }

    /// <summary>Το κείμενο της ένδειξης, π.χ. "EN", "DE", "ΕΛ" (έως 3 χαρακτήρες για καλή εμφάνιση).</summary>
    public string Label { get; set; } = "";

    /// <summary>Χρώμα φόντου σε μορφή #RRGGBB.</summary>
    public string Color { get; set; } = "#5A5A5A";
}

internal static class Log
{
    private static readonly object Gate = new();
    private static DateTime _lastWrite = DateTime.MinValue;

    public static void Write(Exception ex, string context)
    {
        try
        {
            lock (Gate)
            {
                // Μην γεμίσει το αρχείο αν ένα σφάλμα επαναλαμβάνεται σε κάθε κύκλο.
                if (DateTime.Now - _lastWrite < TimeSpan.FromSeconds(30))
                    return;
                _lastWrite = DateTime.Now;

                var file = new FileInfo(GlossaSettings.LogFile);
                if (file.Exists && file.Length > 500_000)
                    file.Delete();
                File.AppendAllText(GlossaSettings.LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {context}: {ex}{Environment.NewLine}");
            }
        }
        catch { }
    }
}
