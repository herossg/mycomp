using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyCompApp;

public class ScriptStep
{
    public string Input { get; set; } = "";
    public string Wait { get; set; } = "";
}

public class HighlightRule
{
    public string Keyword { get; set; } = "";
    public string Color { get; set; } = "#FF0000";
    public string BackColor { get; set; } = "";
}

public class AppSettings
{
    public List<HighlightRule> HighlightRules { get; set; } = new()
    {
        new() { Keyword = "error", Color = "#FF0000" },
        new() { Keyword = "warning", Color = "#FFFF00" },
        new() { Keyword = "success", Color = "#00FF00" }
    };
    public string Path { get; set; } = "";
    public string Module { get; set; } = "";
    public string Protocol { get; set; } = "SSH";
    public string ServerIP { get; set; } = "";
    [JsonConverter(typeof(StringOrIntConverter))]
    public string Port { get; set; } = "22";
    public string UserID { get; set; } = "";
    public string Password { get; set; } = "";
    public string FtpMode { get; set; } = "Passive";
    public string PromptPattern { get; set; } = "$,#,>,%%";
    public List<string> Modules { get; set; } = new() { "XXPO", "XXINV", "XXEMP", "XXMSC" };
    public Dictionary<string, string> FtpPaths { get; set; } = new()
    {
        { "XXPO", "/app/po/" },
        { "XXINV", "/app/inv/" },
        { "XXEMP", "/app/emp/" },
        { "XXMSC", "/app/msc/" }
    };
    public Dictionary<string, List<ScriptStep>> Scripts { get; set; } = new()
    {
        { "XXPO", new List<ScriptStep>
            {
                new() { Input = "", Wait = "$" },
                new() { Input = "cd /app/po", Wait = "$" },
                new() { Input = "ls -l", Wait = "$" }
            }
        },
        { "XXINV", new List<ScriptStep>
            {
                new() { Input = "", Wait = "$" },
                new() { Input = "cd /app/inv", Wait = "$" },
                new() { Input = "ls -l", Wait = "$" }
            }
        },
        { "XXEMP", new List<ScriptStep>
            {
                new() { Input = "", Wait = "$" },
                new() { Input = "cd /app/emp", Wait = "$" },
                new() { Input = "ls -l", Wait = "$" }
            }
        },
        { "XXMSC", new List<ScriptStep>
            {
                new() { Input = "", Wait = "$" },
                new() { Input = "cd /app/msc", Wait = "$" },
                new() { Input = "ls -l", Wait = "$" }
            }
        }
    };

    private static readonly string SettingsDir = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyCompApp");
    private static readonly string SettingsFile = System.IO.Path.Combine(SettingsDir, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static AppSettings Load()
    {
        if (!File.Exists(SettingsFile))
        {
            var defaults = new AppSettings();
            defaults.Save();
            return defaults;
        }

        try
        {
            var json = File.ReadAllText(SettingsFile);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();

            // 이전 프로토콜 값 마이그레이션
            if (settings.Protocol == "SFTP") settings.Protocol = "SSH";
            else if (settings.Protocol == "FTP") settings.Protocol = "TELNET";

            return settings;
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(SettingsDir);
        var json = JsonSerializer.Serialize(this, JsonOptions);
        File.WriteAllText(SettingsFile, json);
    }
}

public class StringOrIntConverter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
            return reader.GetInt64().ToString();
        return reader.GetString() ?? "";
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value);
    }
}
