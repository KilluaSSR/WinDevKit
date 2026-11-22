using Microsoft.UI.Reactor.Hosting.Persistence;

namespace Killua.DevKit.Reactor.Persistence;

/// <summary>Stores Reactor window placement payloads one file per window id.</summary>
internal sealed class FileWindowPersistenceStore(string directory) : IWindowPersistenceStore
{
    private readonly string _directory = directory;

    public bool TryRead(string id, out byte[] data)
    {
        var path = PathFor(id);
        if (File.Exists(path))
        {
            data = File.ReadAllBytes(path);
            return true;
        }

        data = [];
        return false;
    }

    public void Write(string id, byte[] data)
    {
        Directory.CreateDirectory(_directory);
        var path = PathFor(id);
        var temporary = path + ".tmp";
        File.WriteAllBytes(temporary, data);
        File.Move(temporary, path, overwrite: true);
    }

    private string PathFor(string id) =>
        Path.Combine(_directory, string.Concat(id.Select(static character => char.IsLetterOrDigit(character) ? character : '_')) + ".bin");
}
