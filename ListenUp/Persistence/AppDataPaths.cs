using System.IO;

namespace ListenUp.Persistence;

public static class AppDataPaths
{
    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ListenUp");

    public static string DatabasePath => Path.Combine(DataDirectory, "listenup.db");
}
