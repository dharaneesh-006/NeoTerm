static class ProjectFolder
{
    static string DefaultFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NeoTerm", "project.txt");

    public static string Restore(string[] args, string file = null)
    {
        if (args.Length > 0 && Directory.Exists(args[0]))
            return Path.GetFullPath(args[0]);

        try
        {
            string saved = File.ReadAllText(file ?? DefaultFile);
            if (Path.IsPathFullyQualified(saved) && Directory.Exists(saved))
                return saved;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return Environment.CurrentDirectory;
    }

    public static bool Save(string directory, string file = null)
    {
        if (!Directory.Exists(directory)) return false;
        file ??= DefaultFile;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file + ".tmp", Path.GetFullPath(directory));
            File.Move(file + ".tmp", file, true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
