using System.Text.Json;
using Killua.DevKit.Settings;
using Windows.Storage;

namespace Killua.DevKit.Reactor.Settings;

/// <summary>
/// Platform settings store for MSIX apps. Values are stored as JSON text per key, so complex and enum values survive
/// round-trips without the composite-value limitations of <see cref="ApplicationDataContainer"/>.
/// </summary>
public sealed class ApplicationDataSettingsBackend : ISettingsBackend, IDisposable
{
    private readonly ApplicationDataContainer _container = ApplicationData.Current.LocalSettings;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public void Dispose() => _gate.Dispose();

    public ValueTask<IReadOnlyDictionary<string, JsonElement>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var pair in _container.Values)
        {
            if (pair.Value is not string json)
            {
                continue;
            }

            try
            {
                using var document = JsonDocument.Parse(json);
                values[pair.Key] = document.RootElement.Clone();
            }
            catch (JsonException)
            {
            }
        }

        return ValueTask.FromResult<IReadOnlyDictionary<string, JsonElement>>(values);
    }

    public async ValueTask SaveAsync(IReadOnlyDictionary<string, JsonElement> values, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var key in _container.Values.Keys.ToArray())
            {
                if (!values.ContainsKey(key))
                {
                    _container.Values.Remove(key);
                }
            }

            foreach (var (key, value) in values)
            {
                _container.Values[key] = JsonSerializer.Serialize(value);
            }
        }
        finally
        {
            _gate.Release();
        }
    }
}
