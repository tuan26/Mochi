using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mochi.App;

public sealed class AppSettings
{
    public static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mochi");
    private static readonly string FilePath = Path.Combine(Folder, "cai-dat.json");

    public string Name { get; set; } = "Mochi";
    public string Character { get; set; } = "cat";
    public double? Left { get; set; }
    public double? Top { get; set; }
    public bool Small { get; set; }
    public string GatewayUrl { get; set; } = "";
    /// <summary>Mã truy cập, đã mã hóa theo tài khoản Windows (DPAPI).</summary>
    public string? ProtectedToken { get; set; }

    [JsonIgnore]
    public string Token
    {
        get
        {
            if (ProtectedToken is null) return "";
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(ProtectedToken), null, DataProtectionScope.CurrentUser)); }
            catch (Exception e) when (e is CryptographicException or FormatException) { return ""; }
        }
        set => ProtectedToken = value == "" ? null
            : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
    }

    public static AppSettings Load(out bool firstRun)
    {
        firstRun = !File.Exists(FilePath);
        try { return firstRun ? new() : JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        // Không lưu được cài đặt thì vẫn dùng tiếp trong phiên này.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
