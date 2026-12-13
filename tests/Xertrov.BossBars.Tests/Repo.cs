namespace Xertrov.BossBars.Tests;

/// <summary>Paths in the repository, found from the test assembly's folder.</summary>
internal static class Repo {
    public static string Root {
        get {
            string dir = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(dir, "Xertrov.BossBars.slnx"))) { dir = Path.GetDirectoryName(dir)!; }
            return dir;
        }
    }

    public static string Src => Path.Combine(Root, "src", "Xertrov.BossBars");
    public static string Shared => Path.Combine(Src, "Shared");

    public static IEnumerable<string> SourceFiles(string dir) =>
        Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
                 .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                          && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

    public static string Read(string relative) => File.ReadAllText(Path.Combine(Src, relative));
}
