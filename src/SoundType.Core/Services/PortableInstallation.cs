namespace SoundType.Core.Services;

public static class PortableInstallation
{
    public static string RootDirectory => ResolveRootDirectory(AppContext.BaseDirectory);

    public static string ResolveRootDirectory(string applicationDirectory)
    {
        string directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(applicationDirectory));
        if (File.Exists(Path.Combine(directory, "SoundType.dll")))
        {
            DirectoryInfo? ancestor = new(directory);
            while (ancestor?.Parent is not null)
            {
                if (ancestor.Name.Equals("App", StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(Path.Combine(ancestor.Parent.FullName, "SoundType.exe"))) return ancestor.Parent.FullName;
                ancestor = ancestor.Parent;
            }
        }
        return directory;
    }
}
