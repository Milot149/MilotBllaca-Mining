namespace MiningBelt.Core;

public static class DataLocator
{
    public static string FindProjectRoot()
    {
        var env = Environment.GetEnvironmentVariable("MINING_PROJECT_DIR");
        if (!string.IsNullOrEmpty(env) && HasData(env)) return Path.GetFullPath(env);

        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(start);
            for (int i = 0; dir != null && i < 12; i++, dir = dir.Parent)
                if (HasData(dir.FullName)) return dir.FullName;
        }
        throw new FileNotFoundException(
            "candidates.txt not found. Put it in the Mining-Project folder (or set MINING_PROJECT_DIR).");
    }

    public static string FindCandidates()
    {
        var root = FindProjectRoot();
        var direct = Path.Combine(root, "candidates.txt");
        return File.Exists(direct) ? direct : Path.Combine(root, "data", "spoc", "mining", "candidates.txt");
    }

    public static string ResultsDir()
    {
        var dir = Path.Combine(FindProjectRoot(), "results");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static bool HasData(string dir) =>
        File.Exists(Path.Combine(dir, "candidates.txt")) ||
        File.Exists(Path.Combine(dir, "data", "spoc", "mining", "candidates.txt"));
}
