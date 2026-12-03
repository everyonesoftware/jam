using Music.App;
using Xunit;

namespace Music.Core.Tests;

public sealed class JamThemeTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    [Fact]
    public void MissingOrInvalidPreferenceFallsBackToDarkStrawberry()
    {
        var path = Path.Combine(directory, "theme");
        Assert.Equal(new JamThemeChoice("strawberry", "dark"), JamThemeChoice.Read(path));
        Directory.CreateDirectory(directory);
        foreach (var malformed in new[] { "blueberry", "original/light", "orange/system", "Apple/light", "blueberry/light/extra", "apple/light\n" })
        {
            File.WriteAllText(path, malformed);
            Assert.Equal(JamThemeChoice.Default, JamThemeChoice.Read(path));
        }
    }

    [Fact]
    public void DevicePreferenceReopensAndEachAxisChangesIndependently()
    {
        var path = Path.Combine(directory, "theme");
        var light = JamThemeChoice.Default with { Mode = "light" };
        Assert.True(light.TrySave(path));
        Assert.Equal(new JamThemeChoice("strawberry", "light"), JamThemeChoice.Read(path));
        var newFlavor = light with { Flavor = "apple" };
        Assert.True(newFlavor.TrySave(path));
        Assert.Equal(new JamThemeChoice("apple", "light"), JamThemeChoice.Read(path));
        Assert.False((newFlavor with { Mode = "invalid" }).TrySave(path));
        Assert.Equal(newFlavor, JamThemeChoice.Read(path));
        Assert.Single(Directory.GetFiles(directory));
    }

    [Fact]
    public void InaccessiblePreferenceDoesNotPreventApplyingTheChoiceInMemory()
    {
        Directory.CreateDirectory(directory);
        Assert.False((JamThemeChoice.Default with { Flavor = "blueberry" }).TrySave(directory));
        Assert.Equal(JamThemeChoice.Default, JamThemeChoice.Read(directory));
        Assert.Empty(Directory.GetFiles(directory));
    }

    [Fact]
    public void EmbeddedCatalogHasEveryCombinationAndLoadsTheExactSwatchRoles()
    {
        var catalog = JamThemePalette.LoadEmbedded();
        Assert.Equal(12, catalog.Count);
        foreach (var flavor in JamThemeChoice.Flavors)
        foreach (var mode in new[] { "dark", "light" })
        {
            var palette = catalog[new(flavor, mode)];
            Assert.InRange(palette.Background, 0u, 0xffffffu);
            Assert.NotEqual(palette.Background, palette.Surface);
            Assert.NotEqual(palette.Accent, palette.OnAccent);
        }
        Assert.Equal(0xf9a4aeu, catalog[JamThemeChoice.Default].Accent);
    }

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }
}
