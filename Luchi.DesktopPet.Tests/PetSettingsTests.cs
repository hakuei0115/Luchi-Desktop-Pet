using System.Text.Json;

namespace Luchi.DesktopPet.Tests;

public sealed class PetSettingsTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "luchi-tests-" + Guid.NewGuid().ToString("N"));

    private string SettingsPath => Path.Combine(_directory, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void AnimationEffectsDefaultOnAndPersistOffWithoutChangingOtherSettings()
    {
        WriteRaw("{\"GazeTrackingEnabled\":false}");
        var settings = PetSettings.Load(SettingsPath);
        Assert.True(settings.AnimationEffectsEnabled);
        settings.AnimationEffectsEnabled = false;
        settings.Save(SettingsPath);
        var loaded = PetSettings.Load(SettingsPath);
        Assert.False(loaded.AnimationEffectsEnabled);
        Assert.False(loaded.GazeTrackingEnabled);
        Assert.True(loaded.StagedSleepEnabled);
    }

    [Fact]
    public void StargazeAndHugChickPersistIndependently()
    {
        WriteRaw("{\"HugChickEnabled\":false}");
        var settings = PetSettings.Load(SettingsPath);
        Assert.True(settings.StargazeEnabled);
        settings.StargazeEnabled = false;
        settings.HugChickEnabled = true;
        settings.Save(SettingsPath);
        var loaded = PetSettings.Load(SettingsPath);
        Assert.False(loaded.StargazeEnabled);
        Assert.True(loaded.HugChickEnabled);
    }

    [Fact]
    public void HugChickDefaultsOnInOldFilesAndPersistsOff()
    {
        WriteRaw("{}");
        var settings = PetSettings.Load(SettingsPath);
        Assert.True(settings.HugChickEnabled);
        settings.HugChickEnabled = false;
        settings.Save(SettingsPath);
        Assert.False(PetSettings.Load(SettingsPath).HugChickEnabled);
    }

    [Fact]
    public void GazeTrackingEnabled_DefaultsOnAndPersistsOff()
    {
        WriteRaw("{}");
        var settings = PetSettings.Load(SettingsPath);
        Assert.True(settings.GazeTrackingEnabled);
        settings.GazeTrackingEnabled = false;
        settings.Save(SettingsPath);
        Assert.False(PetSettings.Load(SettingsPath).GazeTrackingEnabled);
    }

    [Fact]
    public void NaturalTouchEnabled_DefaultsOnAndPersistsOff()
    {
        WriteRaw("{}");
        var settings = PetSettings.Load(SettingsPath);
        Assert.True(settings.NaturalTouchEnabled);
        settings.NaturalTouchEnabled = false;
        settings.Save(SettingsPath);
        Assert.False(PetSettings.Load(SettingsPath).NaturalTouchEnabled);
    }

    [Fact]
    public void ContextualBehaviorEnabled_DefaultsOnAndPersistsOff()
    {
        WriteRaw("{}");
        var settings = PetSettings.Load(SettingsPath);
        Assert.True(settings.ContextualBehaviorEnabled);
        settings.ContextualBehaviorEnabled = false;
        settings.Save(SettingsPath);
        Assert.False(PetSettings.Load(SettingsPath).ContextualBehaviorEnabled);
    }

    [Fact]
    public void RestTogglesAreIndependentAndDefaultOn()
    {
        WriteRaw("{}");
        var settings = PetSettings.Load(SettingsPath);
        Assert.True(settings.SitRestEnabled && settings.ProneRestEnabled);
        settings.SitRestEnabled = false;
        settings.Save(SettingsPath);
        var loaded = PetSettings.Load(SettingsPath);
        Assert.False(loaded.SitRestEnabled);
        Assert.True(loaded.ProneRestEnabled);
    }

    [Fact]
    public void DraggedPoseDefaultsOnAndPersistsOff()
    {
        WriteRaw("{}");
        var settings = PetSettings.Load(SettingsPath);
        Assert.True(settings.DraggedPoseEnabled);
        settings.DraggedPoseEnabled = false;
        settings.Save(SettingsPath);
        Assert.False(PetSettings.Load(SettingsPath).DraggedPoseEnabled);
    }

    [Fact]
    public void StagedSleepDefaultsOnAndPersistsOff()
    {
        WriteRaw("{}");
        var settings = PetSettings.Load(SettingsPath);
        Assert.True(settings.StagedSleepEnabled);
        settings.StagedSleepEnabled = false;
        settings.Save(SettingsPath);
        Assert.False(PetSettings.Load(SettingsPath).StagedSleepEnabled);
    }

    private void WriteRaw(string content)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(SettingsPath, content);
    }

    [Fact]
    public void Defaults_AreRoamingOnMediumFrequencyMediumSpeed()
    {
        var settings = new PetSettings();

        Assert.True(settings.RoamingEnabled);
        Assert.Equal(RoamingFrequency.Medium, settings.RoamingFrequency);
        Assert.Equal(WalkSpeed.Medium, settings.WalkSpeed);
        Assert.Equal(PetSize.Normal, settings.Size);
        Assert.Equal(ChatterFrequency.Medium, settings.ChatterFrequency);
        Assert.Equal((8d, 20d), settings.RoamingIdleSeconds);
        Assert.Equal(90, settings.WalkSpeedPixelsPerSecond);
    }

    [Fact]
    public void Frequency_LowerIsLongerAndRangesAreValid()
    {
        (double Min, double Max) Range(RoamingFrequency f) =>
            new PetSettings { RoamingFrequency = f }.RoamingIdleSeconds;

        var low = Range(RoamingFrequency.Low);
        var medium = Range(RoamingFrequency.Medium);
        var high = Range(RoamingFrequency.High);

        foreach (var (min, max) in new[] { low, medium, high })
        {
            Assert.True(min > 0);
            Assert.True(min < max);
        }

        Assert.True(low.Min > medium.Min && low.Max > medium.Max);
        Assert.True(medium.Min > high.Min && medium.Max > high.Max);
    }

    [Fact]
    public void WalkSpeed_FasterIsHigher()
    {
        int Speed(WalkSpeed s) =>
            new PetSettings { WalkSpeed = s }.WalkSpeedPixelsPerSecond;

        Assert.True(Speed(WalkSpeed.Slow) < Speed(WalkSpeed.Medium));
        Assert.True(Speed(WalkSpeed.Medium) < Speed(WalkSpeed.Fast));
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var settings = PetSettings.Load(SettingsPath);

        Assert.True(settings.RoamingEnabled);
        Assert.Equal(RoamingFrequency.Medium, settings.RoamingFrequency);
        Assert.Equal(WalkSpeed.Medium, settings.WalkSpeed);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsAllValues()
    {
        new PetSettings
        {
            RoamingEnabled = false,
            RoamingFrequency = RoamingFrequency.High,
            WalkSpeed = WalkSpeed.Fast,
            Size = PetSize.XLarge,
            ChatterFrequency = ChatterFrequency.Low
        }.Save(SettingsPath);

        var loaded = PetSettings.Load(SettingsPath);

        Assert.False(loaded.RoamingEnabled);
        Assert.Equal(RoamingFrequency.High, loaded.RoamingFrequency);
        Assert.Equal(WalkSpeed.Fast, loaded.WalkSpeed);
        Assert.Equal(PetSize.XLarge, loaded.Size);
        Assert.Equal(ChatterFrequency.Low, loaded.ChatterFrequency);
    }

    [Fact]
    public void Load_OldFileWithoutSize_UsesNormal()
    {
        WriteRaw("{ \"WalkSpeed\": \"Fast\" }");

        var loaded = PetSettings.Load(SettingsPath);

        Assert.Equal(WalkSpeed.Fast, loaded.WalkSpeed);
        Assert.Equal(PetSize.Normal, loaded.Size);
    }

    [Fact]
    public void Chatter_OffHasNoInterval_OthersGetFasterWithFrequency()
    {
        (double Min, double Max)? Range(ChatterFrequency f) =>
            new PetSettings { ChatterFrequency = f }.ChatterIntervalSeconds;

        Assert.Null(Range(ChatterFrequency.Off));

        var low = Range(ChatterFrequency.Low)!.Value;
        var medium = Range(ChatterFrequency.Medium)!.Value;
        var high = Range(ChatterFrequency.High)!.Value;

        foreach (var (min, max) in new[] { low, medium, high })
        {
            Assert.True(min > 0 && max > min);
        }

        Assert.True(low.Min > medium.Min && medium.Min > high.Min);
        Assert.True(low.Max > medium.Max && medium.Max > high.Max);
    }

    [Fact]
    public void Save_CreatesMissingDirectory()
    {
        Assert.False(Directory.Exists(_directory));

        new PetSettings().Save(SettingsPath);

        Assert.True(File.Exists(SettingsPath));
    }

    [Fact]
    public void Save_WritesEnumsAsNamesAndOmitsComputedProperties()
    {
        new PetSettings { WalkSpeed = WalkSpeed.Slow }.Save(SettingsPath);

        using var document = JsonDocument.Parse(File.ReadAllText(SettingsPath));
        var root = document.RootElement;

        Assert.Equal("Slow", root.GetProperty("WalkSpeed").GetString());
        Assert.False(root.TryGetProperty("RoamingIdleSeconds", out _));
        Assert.False(root.TryGetProperty("WalkSpeedPixelsPerSecond", out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{ bad json")]
    [InlineData("null")]
    [InlineData("[1, 2, 3]")]
    [InlineData("{ \"WalkSpeed\": \"Warp\" }")]
    [InlineData("{ \"RoamingEnabled\": \"yes\" }")]
    public void Load_UnreadableContent_ReturnsDefaults(string content)
    {
        WriteRaw(content);

        var settings = PetSettings.Load(SettingsPath);

        Assert.True(settings.RoamingEnabled);
        Assert.Equal(RoamingFrequency.Medium, settings.RoamingFrequency);
        Assert.Equal(WalkSpeed.Medium, settings.WalkSpeed);
    }

    [Fact]
    public void Load_PartialFile_KeepsDefaultsForMissingKeys()
    {
        WriteRaw("{ \"RoamingEnabled\": false }");

        var settings = PetSettings.Load(SettingsPath);

        Assert.False(settings.RoamingEnabled);
        Assert.Equal(RoamingFrequency.Medium, settings.RoamingFrequency);
        Assert.Equal(WalkSpeed.Medium, settings.WalkSpeed);
    }

    [Fact]
    public void Save_UnwritableLocation_DoesNotThrow()
    {
        // 把「資料夾」的位置換成一個檔案，建立資料夾必定失敗。
        Directory.CreateDirectory(_directory);
        string blocker = Path.Combine(_directory, "blocker");
        File.WriteAllText(blocker, "x");

        var exception = Record.Exception(() =>
            new PetSettings().Save(Path.Combine(blocker, "settings.json")));

        Assert.Null(exception);
    }
}
