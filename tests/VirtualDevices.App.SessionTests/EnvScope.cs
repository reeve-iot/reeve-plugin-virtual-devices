namespace VirtualDevices.App.SessionTests;

internal sealed class EnvScope : IDisposable
{
    private readonly Dictionary<string, string?> _previous = new(StringComparer.Ordinal);

    public EnvScope Set(string key, string? value)
    {
        if (!_previous.ContainsKey(key))
        {
            _previous[key] = Environment.GetEnvironmentVariable(key);
        }

        Environment.SetEnvironmentVariable(key, value);
        return this;
    }

    public void Dispose()
    {
        foreach (var (key, value) in _previous)
        {
            Environment.SetEnvironmentVariable(key, value);
        }
    }
}
