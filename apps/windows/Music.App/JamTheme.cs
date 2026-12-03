using System.Globalization;
using System.Text.Json;

namespace Music.App;

internal readonly record struct JamThemeChoice(string Flavor, string Mode)
{
    internal static IReadOnlyList<string> Flavors { get; } = Array.AsReadOnly(new[] { "strawberry", "blackberry", "blueberry", "apricot", "orange", "apple" });
    internal static JamThemeChoice Default => new("strawberry", "dark");
    internal bool IsValid => Flavors.Contains(Flavor) && Mode is "dark" or "light";

    internal static JamThemeChoice Read(string path)
    {
        try
        {
            using var reader = File.OpenText(path);
            char[] buffer = new char[32];
            var fields = new string(buffer, 0, reader.ReadBlock(buffer, 0, buffer.Length)).Split('/');
            if (fields.Length == 2 && new JamThemeChoice(fields[0], fields[1]) is { IsValid: true } choice)
                return choice;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        return Default;
    }

    internal bool TrySave(string path)
    {
        if (!IsValid) return false;
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temp, $"{Flavor}/{Mode}");
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temp); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }
}

internal sealed record JamThemePalette(uint Background, uint Surface, uint Raised, uint Border, uint Accent, uint OnAccent, uint Text, uint Muted)
{
    internal const string ResourceName = "Music.App.jam-palettes.json";

    internal static IReadOnlyDictionary<JamThemeChoice, JamThemePalette> LoadEmbedded()
    {
        using var stream = typeof(JamThemePalette).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("Embedded Jam palettes are missing.");
        using var document = JsonDocument.Parse(stream);
        var palettes = new Dictionary<JamThemeChoice, JamThemePalette>();
        foreach (var entry in document.RootElement.EnumerateArray())
        {
            var choice = new JamThemeChoice(entry.GetProperty("flavor").GetString()!, entry.GetProperty("mode").GetString()!);
            if (!choice.IsValid || !palettes.TryAdd(choice, new(
                ReadColor(entry, "background"), ReadColor(entry, "surface"), ReadColor(entry, "raised"), ReadColor(entry, "border"),
                ReadColor(entry, "accent"), ReadColor(entry, "onAccent"), ReadColor(entry, "text"), ReadColor(entry, "muted"))))
                throw new FormatException("Invalid or duplicate Jam palette.");
        }
        if (palettes.Count != JamThemeChoice.Flavors.Count * 2) throw new FormatException("Incomplete Jam palette catalog.");
        return palettes;
    }

    private static uint ReadColor(JsonElement entry, string key)
    {
        var value = entry.GetProperty(key).GetString();
        return value is { Length: 7 } && value[0] == '#' && uint.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var color)
            ? color : throw new FormatException($"Invalid Jam palette color: {key}.");
    }
}
