using System.Globalization;
using System.Collections;
using System.Resources;
using System.Text.RegularExpressions;
using Aprint.Features.Settings;

namespace Aprint.Tests.Settings;

[Collection("Localization")]
public sealed class AppLocalizationTests
{
    [Theory]
    [InlineData("es-ES")]
    [InlineData("es-MX")]
    [InlineData("es-AR")]
    public void SystemSpanishCultureSelectsSpanish(string systemCultureName)
    {
        var culture = AppLocalization.ResolveCulture(
            AppLocalization.SystemLanguageCode,
            CultureInfo.GetCultureInfo(systemCultureName));

        Assert.Equal(AppLocalization.SpanishCode, culture.Name);
    }

    [Fact]
    public void SpanishCultureLoadsSpanishResourcesAndLanguageOption()
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(AppLocalization.SpanishCode);

            Assert.Equal("Capturar ahora", AppLocalization.Translate("Tray.CaptureNow"));
            Assert.Contains(
                AppLocalization.GetLanguageOptions(),
                option => option.Code == AppLocalization.SpanishCode && option.DisplayName == "Español");
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Theory]
    [InlineData("ja")]
    [InlineData("ja-JP")]
    public void SystemJapaneseCultureSelectsJapanese(string systemCultureName)
    {
        var culture = AppLocalization.ResolveCulture(
            AppLocalization.SystemLanguageCode,
            CultureInfo.GetCultureInfo(systemCultureName));

        Assert.Equal(AppLocalization.JapaneseCode, culture.Name);
    }

    [Theory]
    [InlineData("de")]
    [InlineData("de-DE")]
    [InlineData("de-AT")]
    public void SystemGermanCultureSelectsGerman(string systemCultureName)
    {
        var culture = AppLocalization.ResolveCulture(
            AppLocalization.SystemLanguageCode,
            CultureInfo.GetCultureInfo(systemCultureName));

        Assert.Equal(AppLocalization.GermanCode, culture.Name);
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("fr-FR")]
    [InlineData("fr-CA")]
    public void SystemFrenchCultureSelectsFrench(string systemCultureName)
    {
        var culture = AppLocalization.ResolveCulture(
            AppLocalization.SystemLanguageCode,
            CultureInfo.GetCultureInfo(systemCultureName));

        Assert.Equal(AppLocalization.FrenchCode, culture.Name);
    }

    [Theory]
    [InlineData("zh-CN")]
    [InlineData("zh-SG")]
    [InlineData("zh-TW")]
    public void SystemChineseCultureSelectsSimplifiedChinese(string systemCultureName)
    {
        var culture = AppLocalization.ResolveCulture(
            AppLocalization.SystemLanguageCode,
            CultureInfo.GetCultureInfo(systemCultureName));

        Assert.Equal(AppLocalization.ChineseSimplifiedCode, culture.Name);
    }

    [Theory]
    [InlineData("hi")]
    [InlineData("hi-IN")]
    public void SystemHindiCultureSelectsHindi(string systemCultureName)
    {
        var culture = AppLocalization.ResolveCulture(
            AppLocalization.SystemLanguageCode,
            CultureInfo.GetCultureInfo(systemCultureName));

        Assert.Equal(AppLocalization.HindiCode, culture.Name);
    }

    [Theory]
    [InlineData("pt-BR", "Japonês")]
    [InlineData("en-US", "Japanese")]
    [InlineData("es", "Japonés")]
    [InlineData("ja", "日本語")]
    public void JapaneseLanguageOptionIsLocalized(string language, string expectedName)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);

            Assert.Contains(
                AppLocalization.GetLanguageOptions(),
                option => option.Code == AppLocalization.JapaneseCode && option.DisplayName == expectedName);
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void JapaneseResourcesCoverAllDefaultKeys()
    {
        var resources = new ResourceManager("Aprint.Resources.Localization", typeof(AppLocalization).Assembly);
        var defaults = resources.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var japanese = resources.GetResourceSet(CultureInfo.GetCultureInfo("ja"), true, false)!;
        var defaultKeys = defaults.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Order().ToArray();
        var japaneseKeys = japanese.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Order().ToArray();

        Assert.Equal(defaultKeys, japaneseKeys);
        Assert.All(japaneseKeys, key => Assert.False(string.IsNullOrWhiteSpace(japanese.GetString(key))));
        foreach (var key in defaultKeys)
        {
            var defaultPlaceholders = Regex.Matches(defaults.GetString(key)!, @"\{\d+(?:[^}]*)\}")
                .Select(match => match.Value).Order().ToArray();
            var japanesePlaceholders = Regex.Matches(japanese.GetString(key)!, @"\{\d+(?:[^}]*)\}")
                .Select(match => match.Value).Order().ToArray();
            Assert.Equal(defaultPlaceholders, japanesePlaceholders);
        }
    }

    [Fact]
    public void GermanResourcesCoverAllDefaultKeysAndPlaceholders()
    {
        var resources = new ResourceManager("Aprint.Resources.Localization", typeof(AppLocalization).Assembly);
        var defaults = resources.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var german = resources.GetResourceSet(CultureInfo.GetCultureInfo("de"), true, false)!;
        var defaultKeys = defaults.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Order().ToArray();
        var germanKeys = german.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Order().ToArray();

        Assert.Equal(defaultKeys, germanKeys);
        Assert.All(germanKeys, key => Assert.False(string.IsNullOrWhiteSpace(german.GetString(key))));
        foreach (var key in defaultKeys)
        {
            var defaultPlaceholders = Regex.Matches(defaults.GetString(key)!, @"\{\d+(?:[^}]*)\}")
                .Select(match => match.Value).Order().ToArray();
            var germanPlaceholders = Regex.Matches(german.GetString(key)!, @"\{\d+(?:[^}]*)\}")
                .Select(match => match.Value).Order().ToArray();
            Assert.Equal(defaultPlaceholders, germanPlaceholders);
        }
    }

    [Fact]
    public void FrenchResourcesCoverAllDefaultKeysAndPlaceholders()
    {
        var resources = new ResourceManager("Aprint.Resources.Localization", typeof(AppLocalization).Assembly);
        var defaults = resources.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var french = resources.GetResourceSet(CultureInfo.GetCultureInfo("fr"), true, false)!;
        var defaultKeys = defaults.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Order().ToArray();
        var frenchKeys = french.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Order().ToArray();

        Assert.Equal(defaultKeys, frenchKeys);
        Assert.All(frenchKeys, key => Assert.False(string.IsNullOrWhiteSpace(french.GetString(key))));
        foreach (var key in defaultKeys)
        {
            var defaultPlaceholders = Regex.Matches(defaults.GetString(key)!, @"\{\d+(?:[^}]*)\}")
                .Select(match => match.Value).Order().ToArray();
            var frenchPlaceholders = Regex.Matches(french.GetString(key)!, @"\{\d+(?:[^}]*)\}")
                .Select(match => match.Value).Order().ToArray();
            Assert.Equal(defaultPlaceholders, frenchPlaceholders);
        }
    }

    [Fact]
    public void SimplifiedChineseResourcesCoverAllDefaultKeysAndPlaceholders()
    {
        var resources = new ResourceManager("Aprint.Resources.Localization", typeof(AppLocalization).Assembly);
        var defaults = resources.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var chinese = resources.GetResourceSet(CultureInfo.GetCultureInfo("zh-CN"), true, false)!;
        var defaultKeys = defaults.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Order().ToArray();
        var chineseKeys = chinese.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Order().ToArray();

        Assert.Equal(defaultKeys, chineseKeys);
        Assert.All(chineseKeys, key => Assert.False(string.IsNullOrWhiteSpace(chinese.GetString(key))));
        foreach (var key in defaultKeys)
        {
            var defaultPlaceholders = Regex.Matches(defaults.GetString(key)!, @"\{\d+(?:[^}]*)\}")
                .Select(match => match.Value).Order().ToArray();
            var chinesePlaceholders = Regex.Matches(chinese.GetString(key)!, @"\{\d+(?:[^}]*)\}")
                .Select(match => match.Value).Order().ToArray();
            Assert.Equal(defaultPlaceholders, chinesePlaceholders);
        }
    }

    [Fact]
    public void HindiResourcesCoverAllDefaultKeysAndPlaceholders()
    {
        var resources = new ResourceManager("Aprint.Resources.Localization", typeof(AppLocalization).Assembly);
        var defaults = resources.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var hindi = resources.GetResourceSet(CultureInfo.GetCultureInfo("hi"), true, false)!;
        var defaultKeys = defaults.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Order().ToArray();
        var hindiKeys = hindi.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Order().ToArray();

        Assert.Equal(defaultKeys, hindiKeys);
        Assert.All(hindiKeys, key => Assert.False(string.IsNullOrWhiteSpace(hindi.GetString(key))));
        foreach (var key in defaultKeys)
        {
            var defaultPlaceholders = Regex.Matches(defaults.GetString(key)!, @"\{\d+(?:[^}]*)\}")
                .Select(match => match.Value).Order().ToArray();
            var hindiPlaceholders = Regex.Matches(hindi.GetString(key)!, @"\{\d+(?:[^}]*)\}")
                .Select(match => match.Value).Order().ToArray();
            Assert.Equal(defaultPlaceholders, hindiPlaceholders);
        }
    }

    [Fact]
    public void JapaneseCultureLoadsAndFormatsJapaneseResources()
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture("JA");

            Assert.Equal(AppLocalization.JapaneseCode, CultureInfo.CurrentUICulture.Name);
            Assert.Equal("今すぐキャプチャ", AppLocalization.Translate("Tray.CaptureNow"));
            Assert.Equal("画面 2 をキャプチャ", AppLocalization.Format("Capture.Region.ScreenTooltip", 2));
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void GermanCultureLoadsAndFormatsGermanResources()
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture("DE");

            Assert.Equal(AppLocalization.GermanCode, CultureInfo.CurrentUICulture.Name);
            Assert.Equal("Jetzt aufnehmen", AppLocalization.Translate("Tray.CaptureNow"));
            Assert.Equal("Bildschirm 2 aufnehmen", AppLocalization.Format("Capture.Region.ScreenTooltip", 2));
            Assert.Contains(
                AppLocalization.GetLanguageOptions(),
                option => option.Code == AppLocalization.GermanCode && option.DisplayName == "Deutsch");
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void FrenchCultureLoadsAndFormatsFrenchResources()
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture("FR");

            Assert.Equal(AppLocalization.FrenchCode, CultureInfo.CurrentUICulture.Name);
            Assert.Equal("Capturer maintenant", AppLocalization.Translate("Tray.CaptureNow"));
            Assert.Equal("Capturer l’écran 2", AppLocalization.Format("Capture.Region.ScreenTooltip", 2));
            Assert.Contains(
                AppLocalization.GetLanguageOptions(),
                option => option.Code == AppLocalization.FrenchCode && option.DisplayName == "Français");
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void SimplifiedChineseCultureLoadsAndFormatsResources()
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture("ZH-CN");

            Assert.Equal(AppLocalization.ChineseSimplifiedCode, CultureInfo.CurrentUICulture.Name);
            Assert.Equal("立即截图", AppLocalization.Translate("Tray.CaptureNow"));
            Assert.Equal("截取屏幕 2", AppLocalization.Format("Capture.Region.ScreenTooltip", 2));
            Assert.Contains(
                AppLocalization.GetLanguageOptions(),
                option => option.Code == AppLocalization.ChineseSimplifiedCode && option.DisplayName == "简体中文");
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void HindiCultureLoadsAndFormatsHindiResources()
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture("HI");

            Assert.Equal(AppLocalization.HindiCode, CultureInfo.CurrentUICulture.Name);
            Assert.Equal("अभी स्क्रीनशॉट लें", AppLocalization.Translate("Tray.CaptureNow"));
            Assert.Equal("स्क्रीन 2 का स्क्रीनशॉट लें", AppLocalization.Format("Capture.Region.ScreenTooltip", 2));
            Assert.Contains(
                AppLocalization.GetLanguageOptions(),
                option => option.Code == AppLocalization.HindiCode && option.DisplayName == "हिन्दी");
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void ExistingThreadUsesTheNewApplicationCulture()
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        using var cultureApplied = new ManualResetEventSlim();
        string? translatedText = null;
        var thread = new Thread(() =>
        {
            cultureApplied.Wait();
            translatedText = AppLocalization.Translate("Tray.CaptureNow");
        });

        try
        {
            thread.Start();
            AppLocalization.ApplyCulture(AppLocalization.PortugueseBrazilCode);
            cultureApplied.Set();
            Assert.True(thread.Join(TimeSpan.FromSeconds(5)));
            Assert.Equal("Capturar agora", translatedText);
        }
        finally
        {
            cultureApplied.Set();
            if (thread.IsAlive)
            {
                thread.Join();
            }

            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }
}