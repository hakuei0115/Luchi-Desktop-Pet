using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Luchi.DesktopPet;

internal enum RoamingFrequency
{
    Low,
    Medium,
    High
}

internal enum WalkSpeed
{
    Slow,
    Medium,
    Fast
}

// 使用者設定，存成 %AppData%\Luchi\settings.json。
// 讀取失敗（不存在、格式錯誤）一律使用預設值；儲存失敗則忽略，不影響桌寵運作。
internal sealed class PetSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public bool RoamingEnabled { get; set; } = true;

    public RoamingFrequency RoamingFrequency { get; set; } =
        RoamingFrequency.Medium;

    public WalkSpeed WalkSpeed { get; set; } = WalkSpeed.Medium;

    // 待機多久後嘗試漫遊（秒），在範圍內隨機。
    [JsonIgnore]
    public (double Min, double Max) RoamingIdleSeconds =>
        RoamingFrequency switch
        {
            RoamingFrequency.Low => (16, 40),
            RoamingFrequency.High => (4, 10),
            _ => (8, 20)
        };

    // 走路速度（邏輯像素／秒，實際移動時再乘上 DPI 縮放）。
    [JsonIgnore]
    public int WalkSpeedPixelsPerSecond =>
        WalkSpeed switch
        {
            WalkSpeed.Slow => 60,
            WalkSpeed.Fast => 130,
            _ => 90
        };

    private static string FilePath =>
        Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData),
            "Luchi",
            "settings.json");

    public static PetSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var settings = JsonSerializer.Deserialize<PetSettings>(
                    File.ReadAllText(FilePath),
                    JsonOptions);

                if (settings is not null)
                {
                    return settings;
                }
            }
        }
        catch (Exception ex) when (
            ex is IOException or UnauthorizedAccessException or JsonException
                or NotSupportedException)
        {
            // 使用預設值。
        }

        return new PetSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(
                FilePath,
                JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception ex) when (
            ex is IOException or UnauthorizedAccessException)
        {
            // 無法儲存時，本次執行仍使用記憶體中的設定。
        }
    }
}
