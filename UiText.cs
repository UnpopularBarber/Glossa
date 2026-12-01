using System.Globalization;

namespace Glossa;

/// <summary>
/// Κείμενα του μενού σε ελληνικά ή αγγλικά.
/// Menu texts in Greek or English (follows the Windows display language unless "UiLanguage" is set).
/// </summary>
internal static class UiText
{
    private static bool _greek = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "el";

    public static void Configure(string uiLanguage)
    {
        _greek = uiLanguage.ToLowerInvariant() switch
        {
            "el" => true,
            "en" => false,
            _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "el",
        };
    }

    /// <summary>Επιστρέφει το ελληνικό ή το αγγλικό κείμενο.</summary>
    public static string T(string greek, string english) => _greek ? greek : english;
}
