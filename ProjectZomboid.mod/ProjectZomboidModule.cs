using System.Diagnostics;
using System.Globalization;
using WindowsGSH.Core.Modules;
using WindowsGSH.Core.Query;
using WindowsGSH.Core.Servers;

namespace WindowsGSH.Modules.ProjectZomboid;

public sealed class ProjectZomboidModule : IGameServerModule, IManifestBackedModule, IModuleExistingServerImportCapability, IModulePortCapability
{
    private ModuleManifest? _manifest;
    private string _moduleDirectory = AppContext.BaseDirectory;
    private ModuleManifest Manifest => _manifest ??= ModuleManifest.Load(Path.Combine(_moduleDirectory, "module.json"));
    public string Id => Manifest.Id;
    public string Name => Manifest.Name;
    public string Version => Manifest.Version;
    public ModuleCapabilities Capabilities => Manifest.ToCapabilities(false, false);
    public SteamInstallDefinition? SteamInstall => Manifest.ToSteamInstall();
    public ModuleRuntimeDefinition Runtime => Manifest.ToRuntime();
    public void Configure(ModuleManifest manifest, string moduleDirectory) { _manifest = manifest; _moduleDirectory = moduleDirectory; }
    public IReadOnlyList<ConfigFieldDefinition> GetConfigFields() => Manifest.ToConfigFields();
    public IReadOnlyList<ServerPortDefinition> GetPorts() => Manifest.ToPorts();
    public IReadOnlyList<ServerAddonDefinition> GetAddonDefinitions() => Manifest.ToAddons();
    public IReadOnlyList<ServerBackupTargetDefinition> GetBackupTargets() => Manifest.ToBackupTargets();
    public string GetServerName(IReadOnlyDictionary<string, object?> settings) => Get(settings, "server.name", "Project Zomboid Server");
    public ServerDisplayInfo GetDisplayInfo(ServerInstance instance) => new("0.0.0.0", Get(instance.Settings, "network.port", "16261"), Get(instance.Settings, "server.maxPlayers", "16"));

    public Task<InstallPlan> CreateInstallPlanAsync(ServerInstance instance, CancellationToken cancellationToken) => Task.FromResult(new InstallPlan(
        "steamcmd", $"+force_install_dir \"{instance.InstallPath}\" +login anonymous +app_update {SteamInstall?.AppId} validate +quit", instance.InstallPath,
        ["Project Zomboid Dedicated Server is available anonymously through SteamCMD.", "WindowsGSH keeps the Zomboid cache, configuration, database, and saves below the managed installation."]));

    public Task<ProcessStartInfo> CreateStartInfoAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        WriteSettings(instance);
        var batch = Path.Combine(instance.InstallPath, Runtime.StartPath);
        var info = new ProcessStartInfo { FileName = Environment.GetEnvironmentVariable("COMSPEC") ?? "cmd.exe", WorkingDirectory = instance.InstallPath, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        info.ArgumentList.Add("/d");
        info.ArgumentList.Add("/s");
        info.ArgumentList.Add("/c");
        info.ArgumentList.Add(batch);
        info.ArgumentList.Add($"-cachedir={Path.Combine(instance.InstallPath, "Zomboid")}");
        info.ArgumentList.Add($"-servername={Profile(instance)}");
        info.ArgumentList.Add("-adminpassword");
        info.ArgumentList.Add(AdminPassword(instance));
        return Task.FromResult(info);
    }

    public async Task<Process?> StartAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        if (!IsInstallValid(instance)) throw new FileNotFoundException("Project Zomboid StartServer64.bat was not found.", Path.Combine(instance.InstallPath, Runtime.StartPath));
        var process = new Process { StartInfo = await CreateStartInfoAsync(instance, cancellationToken), EnableRaisingEvents = true };
        process.Start();
        return process;
    }

    public async Task StopAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        foreach (var process in ServerProcessLocator.FindProcesses(this, instance.InstallPath))
        {
            using (process)
            {
                if (process.HasExited) continue;
                process.CloseMainWindow();
                await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
                if (!process.HasExited) { process.Kill(true); await process.WaitForExitAsync(cancellationToken); }
            }
        }
    }

    public bool IsInstallValid(ServerInstance instance) => File.Exists(Path.Combine(instance.InstallPath, Runtime.StartPath));
    public string? GetConsoleLogPath(ServerInstance instance) => Path.Combine(instance.InstallPath, "Zomboid", "Logs");
    public Task<QueryResult> QueryAsync(ServerInstance instance, CancellationToken cancellationToken) => Task.FromResult(new QueryResult(ModuleServerStatus.Unknown, Message: "WindowsGSH uses process status for Project Zomboid."));
    public Task<string> ExecuteRconCommandAsync(ServerInstance instance, string command, CancellationToken cancellationToken) => throw new NotSupportedException("Project Zomboid command input is not advertised by this module.");
    public Task<IReadOnlyList<Process>> StartAddonProcessesAsync(ServerInstance instance, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Process>>([]);
    public ServerAddonStatus GetAddonStatus(ServerInstance instance, string addonId) => new(addonId, false, false, "Unknown addon");
    public Task InstallAddonAsync(ServerInstance instance, string addonId, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task RemoveAddonAsync(ServerInstance instance, string addonId, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IReadOnlyDictionary<string, object?>> ReadConfigFileSettingsAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var path = ConfigPath(instance);
        if (!File.Exists(path)) return Task.FromResult<IReadOnlyDictionary<string, object?>>(values);
        var ini = ReadIni(path);
        Copy(ini, values, "PublicName", "server.name"); Copy(ini, values, "Password", "server.password");
        if (ini.TryGetValue("DefaultPort", out var port) && int.TryParse(port, out var parsedPort)) values["network.port"] = parsedPort;
        if (ini.TryGetValue("UDPPort", out var directPort) && int.TryParse(directPort, out var parsedDirectPort)) values["network.directPort"] = parsedDirectPort;
        if (ini.TryGetValue("SteamPort1", out var steamPort1) && int.TryParse(steamPort1, out var parsedSteamPort1)) values["network.steamPort1"] = parsedSteamPort1;
        if (ini.TryGetValue("SteamPort2", out var steamPort2) && int.TryParse(steamPort2, out var parsedSteamPort2)) values["network.steamPort2"] = parsedSteamPort2;
        CopyBool(ini, values, "UPnP", "network.upnp");
        if (ini.TryGetValue("MaxPlayers", out var players) && int.TryParse(players, out var parsedPlayers)) values["server.maxPlayers"] = parsedPlayers;
        if (ini.TryGetValue("Public", out var published) && bool.TryParse(published, out var parsedPublic)) values["server.public"] = parsedPublic;
        CopyBool(ini, values, "PVP", "gameplay.pvp"); CopyBool(ini, values, "PauseEmpty", "gameplay.pauseEmpty");
        if (ini.TryGetValue("HoursForLootRespawn", out var lootHours) && int.TryParse(lootHours, out var parsedLootHours)) values["gameplay.lootRespawnHours"] = parsedLootHours;
        CopyBool(ini, values, "SafehouseAllowTrepass", "gameplay.safehouseTrespass");
        values["server.profile"] = Profile(instance);
        return Task.FromResult<IReadOnlyDictionary<string, object?>>(values);
    }
    public Task WriteConfigFileSettingsAsync(ServerInstance instance, CancellationToken cancellationToken) { WriteSettings(instance); return Task.CompletedTask; }

    public bool CanImport(string path) { try { return File.Exists(Path.Combine(Resolve(path), Runtime.StartPath)); } catch { return false; } }
    public async Task<ModuleExistingServerImportProbe> PreviewImportAsync(string path, CancellationToken cancellationToken)
    {
        var source = Path.GetFullPath(path); var install = Resolve(source);
        if (!File.Exists(Path.Combine(install, Runtime.StartPath))) throw new InvalidDataException("StartServer64.bat was not found.");
        var settings = await ReadConfigFileSettingsAsync(new ServerInstance("import", "Project Zomboid", Id, source, install, Path.Combine(source, "ServerConfig.json"), new Dictionary<string, object?>()), cancellationToken);
        var warnings = Directory.Exists(Path.Combine(install, "Zomboid")) ? [] : new List<string> { "Managed Zomboid data was not found. Copy existing %USERPROFILE%\\Zomboid data manually before starting if this server used the default location." };
        return new ModuleExistingServerImportProbe(Path.GetFileName(source), install, settings, warnings);
    }

    private string Resolve(string path) { var source = Path.GetFullPath(path); if (File.Exists(Path.Combine(source, Runtime.StartPath))) return source; var files = Path.Combine(source, "serverfiles"); return File.Exists(Path.Combine(files, Runtime.StartPath)) ? files : source; }
    private static string Profile(ServerInstance instance) { var value = Get(instance.Settings, "server.profile", "servertest"); if (value.Length > 64 || value.Any(c => !char.IsLetterOrDigit(c) && c is not '-' and not '_')) throw new InvalidDataException("Server Profile may contain only letters, numbers, hyphens, and underscores."); return value; }
    private static string AdminPassword(ServerInstance instance)
    {
        var value = Get(instance.Settings, "admin.password", "");
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException("Administrator Password is required before starting Project Zomboid for the first time.");
        }

        if (value.Length > 128 || value.Any(character =>
                !char.IsLetterOrDigit(character) && character is not '-' and not '_' and not '.' and not '@' and not '#' and not '+' and not '='))
        {
            throw new InvalidDataException("Administrator Password may contain letters, numbers, and these symbols: - _ . @ # + =");
        }

        return value;
    }
    private static string ConfigPath(ServerInstance instance) => Path.Combine(instance.InstallPath, "Zomboid", "Server", Profile(instance) + ".ini");
    private static void WriteSettings(ServerInstance instance) { var path = ConfigPath(instance); Directory.CreateDirectory(Path.GetDirectoryName(path)!); var values = File.Exists(path) ? ReadIni(path) : new(StringComparer.OrdinalIgnoreCase); values["PublicName"] = Get(instance.Settings, "server.name", "Project Zomboid Server"); values["Password"] = Get(instance.Settings, "server.password", ""); values["DefaultPort"] = Port(instance, "network.port", 16261).ToString(CultureInfo.InvariantCulture); values["UDPPort"] = Port(instance, "network.directPort", 16262).ToString(CultureInfo.InvariantCulture); values["SteamPort1"] = Port(instance, "network.steamPort1", 8766).ToString(CultureInfo.InvariantCulture); values["SteamPort2"] = Port(instance, "network.steamPort2", 8767).ToString(CultureInfo.InvariantCulture); values["UPnP"] = Bool(instance,"network.upnp",false); values["MaxPlayers"] = Get(instance.Settings, "server.maxPlayers", "16"); values["Public"] = Get(instance.Settings, "server.public", "true").ToLowerInvariant(); values["PVP"] = Bool(instance,"gameplay.pvp",true); values["PauseEmpty"] = Bool(instance,"gameplay.pauseEmpty",true); values["HoursForLootRespawn"] = Number(instance,"gameplay.lootRespawnHours",0,0,8760); values["SafehouseAllowTrepass"] = Bool(instance,"gameplay.safehouseTrespass",true); File.WriteAllLines(path, values.Select(item => $"{item.Key}={item.Value}")); }
    private static Dictionary<string, string> ReadIni(string path) => File.ReadLines(path).Select(line => line.Split('=', 2)).Where(parts => parts.Length == 2).ToDictionary(parts => parts[0].Trim(), parts => parts[1].Trim(), StringComparer.OrdinalIgnoreCase);
    private static void Copy(Dictionary<string, string> source, Dictionary<string, object?> target, string from, string to) { if (source.TryGetValue(from, out var value)) target[to] = value; }
    private static void CopyBool(Dictionary<string,string> source,Dictionary<string,object?> target,string from,string to) { if(source.TryGetValue(from,out var value)&&bool.TryParse(value,out var parsed))target[to]=parsed; }
    private static string Bool(ServerInstance instance,string key,bool fallback)=>bool.TryParse(Get(instance.Settings,key,fallback.ToString()),out var value)?value.ToString().ToLowerInvariant():fallback.ToString().ToLowerInvariant();
    private static string Number(ServerInstance instance,string key,int fallback,int min,int max)=>int.TryParse(Get(instance.Settings,key,fallback.ToString()),out var value)&&value>=min&&value<=max?value.ToString(CultureInfo.InvariantCulture):fallback.ToString(CultureInfo.InvariantCulture);
    private static int Port(ServerInstance instance, string key, int fallback) => int.TryParse(Get(instance.Settings, key, fallback.ToString(CultureInfo.InvariantCulture)), out var value) && value is >= 1 and <= 65535 ? value : fallback;
    private static string Get(IReadOnlyDictionary<string, object?> settings, string key, string fallback) => settings.TryGetValue(key, out var value) && value is not null ? value.ToString()!.Trim() : fallback;
}
