// The standalone's rules, checked on the source: the shared code names no ff33.control type (ff33 compiles Shared/
// into its own DLL, so the two hosts meet only at BarHost.cs's interfaces); the mod stands down before it hooks or
// subscribes anything when ff33.control is loaded (one bar, one pair of native-OD hooks); no reflection into
// Fahrenheit; display only (no game writes, no game calls, no readout handed to anyone).

namespace Xertrov.BossBars.Tests;

using System.Text.RegularExpressions;
using Xunit;

public class StandaloneRulesTests {
    /// <summary>Source with // and /* */ comments and string literals' contents removed (history notes name ff33
    ///     types; the code must not).</summary>
    private static string code(string path) {
        string s = File.ReadAllText(path);
        s = Regex.Replace(s, @"/\*.*?\*/", " ", RegexOptions.Singleline);
        s = Regex.Replace(s, @"//[^\n]*", " ");
        s = Regex.Replace(s, "\"(?:[^\"\\\\\\n]|\\\\.)*\"", "\"\"");
        return s;
    }

    private static IEnumerable<(string file, string code)> sources() =>
        Repo.SourceFiles(Repo.Src).Select(f => (Path.GetRelativePath(Repo.Src, f), code(f)));

    private static readonly string[] FF33_TYPES = [
        "Ff33", "ControlModule", "McpOsdModule", "OsdAlphaHost", "OsdArea", "BossSfxModule", "InputDisplay",
        "EventRing", "McpServer",
    ];

    [Fact]
    public void the_source_tree_is_found() => Assert.True(sources().Count() > 20);

    [Fact]
    public void no_source_names_an_ff33_control_type() {
        var hits = from s in sources()
                   from t in FF33_TYPES
                   where Regex.IsMatch(s.code, $@"\b{t}\b")
                   select $"{s.file}: {t}";
        Assert.Empty(hits);
    }

    [Fact]
    public void no_reflection() {
        var hits = from s in sources()
                   from t in new[] { "System.Reflection", "BindingFlags", "GetField(", "GetProperty(", "GetMethod(", "Activator." }
                   where s.code.Contains(t)
                   select $"{s.file}: {t}";
        Assert.Empty(hits);
    }

    [Fact]
    public void no_readout_leaves_the_mod() {
        // the bars are a viewer overlay: no socket, no file written, no JSON handed out, no module-to-module API
        var hits = from s in sources()
                   from t in new[] { "System.Net", "TcpListener", "Socket", "File.Write", "FileStream(", "JsonSerializer",
                                     "FhModuleHandle", "Process.Start" }
                   where s.code.Contains(t)
                   select $"{s.file}: {t}";
        Assert.Empty(hits);
    }

    [Fact]
    public void no_game_function_is_called_and_hooks_chain_the_original_first() {
        // FhCallHandle .hook() is the only way in; nothing calls .fnptr except a chained next(...)
        foreach (var (file, c) in sources()) {
            foreach (Match m in Regex.Matches(c, @"\.fnptr\b")) {
                string line = c[..m.Index].Split('\n').Length.ToString();
                string around = c.Substring(Math.Max(0, m.Index - 200), Math.Min(200, m.Index));
                Assert.True(around.Contains("chain_from("), $"{file}:{line}: .fnptr outside a chained next");
            }
        }
    }

    [Fact]
    public void the_stand_down_check_comes_before_any_hook_or_subscription() {
        string c = code(Path.Combine(Repo.Src, "BossBarsModule.cs"));
        int init = c.IndexOf("public override bool init(", StringComparison.Ordinal);
        Assert.True(init > 0, "init not found");
        string body = c[init..];
        int check = body.IndexOf("StandDown.ff33_loaded(", StringComparison.Ordinal);
        Assert.True(check > 0, "the stand-down check is not in init");
        int ret = body.IndexOf("return true;", check, StringComparison.Ordinal);
        foreach (string t in new[] { ".hook(", ".subscribe(", "hook_native_od(", "new BarRenderer(", "new BarFeed(" }) {
            int at = body.IndexOf(t, StringComparison.Ordinal);
            Assert.True(at > ret, $"{t} runs before the stand-down return");
        }
        // and nothing hooks or subscribes outside init (the constructor only makes the settings provider)
        string before = c[..init];
        Assert.DoesNotContain(".hook(", before);
        Assert.DoesNotContain(".subscribe(", before);
    }

    [Fact]
    public void a_standing_down_module_draws_nothing() {
        string c = code(Path.Combine(Repo.Src, "BossBarsModule.cs"));
        int r = c.IndexOf("public override void render_imgui()", StringComparison.Ordinal);
        Assert.True(r > 0);
        string head = c.Substring(r, 200);
        Assert.Contains("if (_standing_down", head);
        Assert.Contains("return;", head);
    }

    [Fact]
    public void only_the_shared_bars_are_compiled_into_ff33() {
        // ff33.control compiles src/Xertrov.BossBars/Shared/**; the standalone's module and its stand-down rule stay
        // out of it (BossBarsModule would be a second FhModule in ff33.control's DLL)
        Assert.False(File.Exists(Path.Combine(Repo.Shared, "BossBarsModule.cs")));
        Assert.True(File.Exists(Path.Combine(Repo.Src, "BossBarsModule.cs")));
        Assert.True(File.Exists(Path.Combine(Repo.Src, "StandDown.Pure.cs")));
        Assert.DoesNotContain(Repo.SourceFiles(Repo.Shared), f => code(f).Contains(": FhModule"));
    }

    [Theory]
    [InlineData(new[] { "xertrov.bossbars", "ff33.control" }, true)]
    [InlineData(new[] { "ff33.control", "xertrov.bossbars" }, true)]
    [InlineData(new[] { "FF33.Control" }, true)]
    [InlineData(new[] { "xertrov.bossbars" }, false)]
    [InlineData(new[] { "xertrov.bossbars", "ff33.devtools", "ff33.probe" }, false)]
    [InlineData(new string[0], false)]
    public void stands_down_only_when_ff33_control_is_loaded(string[] ids, bool expected) =>
        Assert.Equal(expected, StandDown.ff33_loaded(ids));

    [Fact]
    public void a_null_id_is_not_ff33() => Assert.False(StandDown.ff33_loaded([null, "xertrov.bossbars"]));

    [Fact]
    public void the_ff33_id_is_its_assembly_name() {
        // ff33's manifest id is its AssemblyName; when the ff33 checkout sits beside this repo, pin the two together
        string csproj = Path.Combine(Repo.Root, "..", "ff33", "mod", "control", "ff33.control.csproj");
        if (!File.Exists(csproj)) { return; }
        Assert.Contains($"<AssemblyName>{StandDown.FF33_CONTROL_ID}</AssemblyName>", File.ReadAllText(csproj));
    }

    [Fact]
    public void no_achievement_block_and_no_game_memory_writes_outside_the_hooks() {
        // display only: no Steam calls, and no write through a game pointer in the shared code
        foreach (var (file, c) in sources()) {
            Assert.DoesNotContain("SteamUserStats", c);
            Assert.DoesNotContain("Marshal.Write", c);
            Assert.DoesNotContain("WriteProcessMemory", c);
            Assert.DoesNotContain("VirtualProtect", c);
        }
    }

    [Fact]
    public void the_settings_page_says_it_does_nothing_beside_ff33() {
        // review r1 L2: Fahrenheit builds the page in the constructor, before the load order is known, so the page itself
        // says plainly that it is unused while ff33.control is loaded
        string lang = File.ReadAllText(Path.Combine(Repo.Src, "lang", "Xertrov.BossBars.BossBarsModule", "en-US.json"));
        var page = System.Text.Json.JsonDocument.Parse(lang).RootElement;
        Assert.Contains("ff33.control", page.GetProperty("settings.desc").GetString());
        Assert.Contains("do nothing", page.GetProperty("settings.desc").GetString());
        Assert.Contains("do nothing", File.ReadAllText(Path.Combine(Repo.Root, "README.md")));
    }

    [Fact]
    public void every_setting_has_a_name_and_a_description() {
        string lang = File.ReadAllText(Path.Combine(Repo.Src, "lang", "Xertrov.BossBars.BossBarsModule", "en-US.json"));
        string settings = File.ReadAllText(Path.Combine(Repo.Shared, "Game", "BarSettings.cs"));
        var ids = Regex.Matches(settings, "new\\(\"(hpbars[^\"]*)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(19, ids.Count);
        foreach (string id in ids) {
            Assert.Contains($"\"settings.{id}.name\"", lang);
            Assert.Contains($"\"settings.{id}.desc\"", lang);
        }
    }

    [Fact]
    public void every_choice_value_has_a_name() {
        // Fahrenheit shows a choice by "settings.{id}.values.{member}.name"; without the text F7 shows the raw key
        string lang = File.ReadAllText(Path.Combine(Repo.Src, "lang", "Xertrov.BossBars.BossBarsModule", "en-US.json"));
        string settings = File.ReadAllText(Path.Combine(Repo.Shared, "Game", "BarSettings.cs"));
        var choices = Regex.Matches(settings, "FhSettingEnumChoice<(\\w+)> \\w+ = new\\(\"([^\"]+)\"");
        Assert.Equal(6, choices.Count);
        foreach (Match m in choices) {
            Type t = typeof(OverkillLook).Assembly.GetType("Xertrov.BossBars." + m.Groups[1].Value)!;
            foreach (string member in Enum.GetNames(t)) { Assert.Contains($"\"settings.{m.Groups[2].Value}.values.{member}.name\"", lang); }
        }
    }
}
