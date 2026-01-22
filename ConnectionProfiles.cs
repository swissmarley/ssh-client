using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SshClientApp;

public sealed class ConnectionProfileStore
{
    private readonly string _storePath;

    public ConnectionProfileStore()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        _storePath = Path.Combine(appData, "SshClientApp", "connections.json");
    }

    public IReadOnlyList<ConnectionProfile> Load()
    {
        if (!File.Exists(_storePath))
        {
            return Array.Empty<ConnectionProfile>();
        }

        var json = File.ReadAllText(_storePath);
        var profiles = JsonSerializer.Deserialize<List<ConnectionProfile>>(json);
        return profiles ?? new List<ConnectionProfile>();
    }

    public void Save(IReadOnlyList<ConnectionProfile> profiles)
    {
        var directory = Path.GetDirectoryName(_storePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(profiles, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_storePath, json);
    }

    public string Protect(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var bytes = Encoding.UTF8.GetBytes(value);
        var protectedBytes = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(protectedBytes);
    }

    public string Unprotect(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        try
        {
            var bytes = Convert.FromBase64String(value);
            var unprotected = ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(unprotected);
        }
        catch (CryptographicException)
        {
            return string.Empty;
        }
        catch (FormatException)
        {
            return string.Empty;
        }
    }
}

public sealed class ConnectionProfile
{
    public string Name { get; init; } = string.Empty;
    public string Host { get; init; } = string.Empty;
    public int Port { get; init; } = 22;
    public string Username { get; init; } = string.Empty;
    public bool UseKey { get; init; }
    public string? KeyPath { get; init; }
    public string? PasswordProtected { get; init; }
    public string? KeyPassphraseProtected { get; init; }
}
