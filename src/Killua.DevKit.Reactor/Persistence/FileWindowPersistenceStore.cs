using System.Globalization;
using System.Text;
using Microsoft.UI.Reactor.Hosting.Persistence;

namespace Killua.DevKit.Reactor.Persistence;

internal sealed class FileWindowPersistenceStore(string directory) : IWindowPersistenceStore
{
    private readonly string _directory = directory;

    public bool TryRead(string id, out byte[] data)
    {
        try
        {
            var path = PathFor(id);
            if (File.Exists(path))
            {
                data = File.ReadAllBytes(path);
                return true;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }

        data = [];
        return false;
    }

    public void Write(string id, byte[] data)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            var path = PathFor(id);
            var temporary = path + ".tmp";
            File.WriteAllBytes(temporary, data);
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    internal string PathFor(string id)
    {
        var builder = new StringBuilder(id.Length + 8);
        foreach (var character in id)
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                builder.Append(character);
            }
            else
            {
                builder.Append('_');
                builder.Append(((int)character).ToString("X4", CultureInfo.InvariantCulture));
            }
        }

        if (builder.Length == 0)
        {
            builder.Append("window");
        }

        builder.Append(".bin");
        return Path.Combine(_directory, builder.ToString());
    }
}
