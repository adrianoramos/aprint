using System.Globalization;
using System.Resources;

namespace Aprint.Features.Settings;

public static class AppLocalization
{
    public const string SystemLanguageCode = "system";
    public const string PortugueseBrazilCode = "pt-BR";
    public const string EnglishUsCode = "en-US";
    public const string SpanishCode = "es";
    public const string JapaneseCode = "ja";
    public const string GermanCode = "de";
    public const string FrenchCode = "fr";
    public const string ChineseSimplifiedCode = "zh-CN";
    public const string HindiCode = "hi";

    private static readonly CultureInfo PortugueseBrazil = CultureInfo.GetCultureInfo(PortugueseBrazilCode);
    private static readonly CultureInfo EnglishUs = CultureInfo.GetCultureInfo(EnglishUsCode);
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo(SpanishCode);
    private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo(JapaneseCode);
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo(GermanCode);
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo(FrenchCode);
    private static readonly CultureInfo ChineseSimplified = CultureInfo.GetCultureInfo(ChineseSimplifiedCode);
    private static readonly CultureInfo Hindi = CultureInfo.GetCultureInfo(HindiCode);
    private static readonly ResourceManager ResourceManager = new("Aprint.Resources.Localization", typeof(AppLocalization).Assembly);
    private static CultureInfo _culture = CultureInfo.CurrentUICulture;

    public static void ApplyCulture(string? languageCode)
    {
        var culture = ResolveCulture(languageCode);
        Volatile.Write(ref _culture, culture);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }

    public static CultureInfo ResolveCulture(string? languageCode)
        => ResolveCulture(languageCode, CultureInfo.InstalledUICulture);

    internal static CultureInfo ResolveCulture(string? languageCode, CultureInfo systemCulture)
    {
        if (string.Equals(languageCode, PortugueseBrazilCode, StringComparison.OrdinalIgnoreCase))
        {
            return PortugueseBrazil;
        }

        if (string.Equals(languageCode, EnglishUsCode, StringComparison.OrdinalIgnoreCase))
        {
            return EnglishUs;
        }

        if (string.Equals(languageCode, SpanishCode, StringComparison.OrdinalIgnoreCase))
        {
            return Spanish;
        }

        if (string.Equals(languageCode, JapaneseCode, StringComparison.OrdinalIgnoreCase))
        {
            return Japanese;
        }

        if (string.Equals(languageCode, GermanCode, StringComparison.OrdinalIgnoreCase))
        {
            return German;
        }

        if (string.Equals(languageCode, FrenchCode, StringComparison.OrdinalIgnoreCase))
        {
            return French;
        }

        if (string.Equals(languageCode, ChineseSimplifiedCode, StringComparison.OrdinalIgnoreCase))
        {
            return ChineseSimplified;
        }

        if (string.Equals(languageCode, HindiCode, StringComparison.OrdinalIgnoreCase))
        {
            return Hindi;
        }

        return ResolveSystemCulture(systemCulture);
    }

    public static string Translate(string key) =>
        ResourceManager.GetString(key, Volatile.Read(ref _culture)) ?? key;

    public static string Format(string key, params object[] args) =>
        string.Format(Volatile.Read(ref _culture), Translate(key), args);

    public static IReadOnlyList<(string Code, string DisplayName)> GetLanguageOptions() =>
    [
        (SystemLanguageCode, Translate("Settings.LanguageSystem")),
        (PortugueseBrazilCode, Translate("Settings.LanguagePortugueseBrazil")),
        (EnglishUsCode, Translate("Settings.LanguageEnglishUs")),
        (SpanishCode, Translate("Settings.LanguageSpanish")),
        (JapaneseCode, Translate("Settings.LanguageJapanese")),
        (GermanCode, Translate("Settings.LanguageGerman")),
        (FrenchCode, Translate("Settings.LanguageFrench")),
        (ChineseSimplifiedCode, Translate("Settings.LanguageChineseSimplified")),
        (HindiCode, Translate("Settings.LanguageHindi")),
    ];

    private static CultureInfo ResolveSystemCulture(CultureInfo systemCulture)
    {
        if (string.Equals(systemCulture.Name, PortugueseBrazilCode, StringComparison.OrdinalIgnoreCase))
        {
            return PortugueseBrazil;
        }

        if (systemCulture.TwoLetterISOLanguageName.Equals("es", StringComparison.OrdinalIgnoreCase))
        {
            return Spanish;
        }

        if (systemCulture.TwoLetterISOLanguageName.Equals("ja", StringComparison.OrdinalIgnoreCase))
        {
            return Japanese;
        }

        if (systemCulture.TwoLetterISOLanguageName.Equals("de", StringComparison.OrdinalIgnoreCase))
        {
            return German;
        }

        if (systemCulture.TwoLetterISOLanguageName.Equals("fr", StringComparison.OrdinalIgnoreCase))
        {
            return French;
        }

        if (systemCulture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase))
        {
            return ChineseSimplified;
        }

        if (systemCulture.TwoLetterISOLanguageName.Equals("hi", StringComparison.OrdinalIgnoreCase))
        {
            return Hindi;
        }

        if (systemCulture.TwoLetterISOLanguageName.Equals("en", StringComparison.OrdinalIgnoreCase))
        {
            return EnglishUs;
        }

        return EnglishUs;
    }
}
