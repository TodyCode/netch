using System.Text.Json;
using System.Text.Json.Serialization;
using Netch.JsonConverter;
using Netch.Models;

namespace Netch.Utils;

/// <summary>Owns persistence state for one configuration directory.</summary>
public sealed class ConfigurationStore
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _options = Global.NewCustomJsonSerializerOptions();
    private bool _loaded;
    private bool _recoveredFromBackup;

    public string DirectoryPath { get; }
    public string FilePath => Path.Combine(DirectoryPath, "settings.json");
    public string BackupPath => FilePath + ".bak";

    public ConfigurationStore(string directoryPath)
    {
        DirectoryPath = directoryPath;
        _options.Converters.Add(new ServerConverterWithTypeDiscriminator());
        _options.Converters.Add(new JsonStringEnumConverter());
    }

    public async Task<Setting> LoadAsync()
    {
        await _gate.WaitAsync();
        try
        {
            _loaded = false;
            _recoveredFromBackup = false;
            var primaryExists = File.Exists(FilePath);
            var backupExists = File.Exists(BackupPath);
            if (!primaryExists && !backupExists)
            {
                var defaults = new Setting();
                await SaveCoreAsync(defaults);
                _loaded = true;
                return defaults;
            }

            Exception? primaryError = null;
            if (primaryExists)
            {
                try
                {
                    var settings = await ReadAsync(FilePath);
                    _loaded = true;
                    return settings;
                }
                catch (Exception ex)
                {
                    primaryError = ex;
                    Log.Error(ex, "Load primary configuration failed: {FileName}", FilePath);
                }
            }

            if (backupExists)
            {
                try
                {
                    var settings = await ReadAsync(BackupPath);
                    _recoveredFromBackup = true;
                    _loaded = true;
                    Log.Warning("Loaded backup configuration: {FileName}", BackupPath);
                    return settings;
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Load backup configuration failed: {FileName}", BackupPath);
                    throw new IOException("No readable configuration. Existing files were preserved.", ex);
                }
            }

            throw new IOException("No readable configuration. Existing files were preserved.", primaryError);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Setting> ReadAsync(string path)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true);
        var settings = await JsonSerializer.DeserializeAsync<Setting>(stream, _options)
            ?? throw new JsonException("Configuration is null.");
        CheckSetting(settings);
        return settings;
    }

    private static void ValidateRequiredCollections(Setting settings)
    {
        if (settings.Server == null || settings.Profiles == null || settings.AioDNS == null ||
            settings.Server.Any(s => s == null) || settings.Profiles.Any(p => p == null))
            throw new JsonException("Required configuration collections or entries are null.");
    }

    private static void CheckSetting(Setting settings)
    {
        ValidateRequiredCollections(settings);
        settings.Profiles.RemoveAll(p => (string.IsNullOrEmpty(p.ServerHostname) && string.IsNullOrEmpty(p.ServerRemark)) ||
            (string.IsNullOrEmpty(p.ModeFileName) && string.IsNullOrEmpty(p.ModeRemark)));

        if (settings.Profiles.Select(p => p.Index).Distinct().Count() != settings.Profiles.Count)
            for (var i = 0; i < settings.Profiles.Count; i++)
                settings.Profiles[i].Index = i;

        settings.AioDNS.ChinaDNS = DnsUtils.AppendPort(settings.AioDNS.ChinaDNS);
        settings.AioDNS.OtherDNS = DnsUtils.AppendPort(settings.AioDNS.OtherDNS);
    }

    public async Task SaveAsync(Setting settings)
    {
        await _gate.WaitAsync();
        try
        {
            if (!_loaded)
                throw new InvalidOperationException("Configuration has not been loaded successfully. Saving is blocked.");
            await SaveCoreAsync(settings);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveCoreAsync(Setting settings)
    {
        // Null properties are omitted by the serializer, so validate before writing too.
        ValidateRequiredCollections(settings);
        Directory.CreateDirectory(DirectoryPath);
        var tempFile = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(tempFile, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, true))
            {
                await JsonSerializer.SerializeAsync(stream, settings, _options);
                await stream.FlushAsync();
                stream.Flush(flushToDisk: true);
            }

            // Verify the temporary configuration before replacing the primary.
            await ReadAsync(tempFile);
            if (File.Exists(FilePath))
            {
                // Preserve the known-good backup and archive the failed primary after recovery.
                var backupTarget = _recoveredFromBackup
                    ? FilePath + ".corrupt-" + Guid.NewGuid().ToString("N")
                    : BackupPath;
                File.Replace(tempFile, FilePath, backupTarget);
            }
            else
            {
                File.Move(tempFile, FilePath);
            }
            _recoveredFromBackup = false;
        }
        finally
        {
            try
            {
                if (File.Exists(tempFile))
                    File.Delete(tempFile);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Could not remove temporary configuration: {FileName}", tempFile);
            }
        }
    }
}
