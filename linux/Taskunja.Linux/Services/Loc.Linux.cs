using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Taskunja.App.Services;

/// <summary>Linux part: texts come from embedded JSON files (generated from tools/strings.py).</summary>
public static partial class L
{
    private static Dictionary<string, string> _texts = [];

    /// <summary>Text language in use, e.g. "de".</summary>
    public static string Language { get; private set; } = "en-US";

    public static void Init(string language)
    {
        var culture = string.IsNullOrEmpty(language) ? CultureInfo.CurrentUICulture : CultureInfo.GetCultureInfo(language);
        if (culture.Equals(CultureInfo.InvariantCulture)) culture = CultureInfo.GetCultureInfo("en-US"); // LANG=C
        if (!string.IsNullOrEmpty(language) || CultureInfo.CurrentCulture.Equals(CultureInfo.InvariantCulture))
        {
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }
        Language = Supported.FirstOrDefault(t => t.Equals(culture.Name, StringComparison.OrdinalIgnoreCase))
            ?? Supported.FirstOrDefault(t => t.Split('-')[0] == culture.TwoLetterISOLanguageName)
            ?? "en-US";
        _texts = Load(Language);
    }

    internal static Dictionary<string, string> Load(string tag)
    {
        using var stream = typeof(L).Assembly.GetManifestResourceStream($"Strings/{tag}.json");
        return stream is null ? [] : JsonSerializer.Deserialize(stream, StringsJson.Default.DictionaryStringString) ?? [];
    }

    public static string S(string key) => _texts.GetValueOrDefault(key, key);
}

[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class StringsJson : JsonSerializerContext;
