using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Killua.DevKit.Settings;

/// <summary>
/// File-backed settings for unpackaged apps and portable builds. Writes go to a sibling temp file and replace the target,
/// so a crash never leaves a half-written settings file.
/// </summary>
public sealed class JsonFileSettingsBackend : ISettingsBackend, IDisposable
{
    private static readonly JsonSerializerOptions EnvelopeJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _path;
    private readonly ILogger<JsonFileSettingsBackend> _logger;
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    public JsonFileSettingsBackend(string path, ILogger<JsonFileSettingsBackend>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
        _logger = logger ?? NullLogger<JsonFileSettingsBackend>.Instance;
    }

    public string Path => _path;

    public void Dispose() => _writeGate.Dispose();

    public async ValueTask<IReadOnlyDictionary<string, JsonElement>> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_path))
        {
            return new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        }

        try
        {
            await using var stream = File.OpenRead(_path);
            var data = await JsonSerializer
                .DeserializeAsync<Dictionary<string, JsonElement>>(stream, EnvelopeJson, cancellationToken)
                .ConfigureAwait(false);

            return data is null
                ? new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                : data;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Settings file '{Path}' could not be read.", _path);
            Quarantine();
            return new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        }
    }

    public async ValueTask SaveAsync(IReadOnlyDictionary<string, JsonElement> values, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var directory = System.IO.Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var temporary = _path + ".tmp";
            await using (var stream = new FileStream(
                temporary,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous))
            {
                await JsonSerializer.SerializeAsync(stream, values, EnvelopeJson, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(temporary, _path, overwrite: true);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    private void Quarantine()
    {        try
        {
            if (!File.Exists(_path))
            {
                return;
            }

            var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            File.Move(_path, $"{_path}.corrupt-{stamp}", overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Corrupt settings file '{Path}' could not be quarantined.", _path);
        }
    }
}
