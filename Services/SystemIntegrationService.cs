using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Xml.Linq;

namespace GamerRadio.Services;

/// <summary>Start-with-Windows, the app version and the update check.</summary>
public class SystemIntegrationService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "RPGGamerRadio";
    private const string ShortcutName = "RPG Radio Premium.appref-ms";
    private const string PublisherFolder = "Libertas Infinitum (Derek Gooding)";
    private const string DeploymentManifestUrl =
        "https://raw.githubusercontent.com/DerekGooding/RPGGamers-Radio-Premium/main/bin/publish/GamerRadio.application";

    /// <summary>The installed ClickOnce version when installed that way, else the assembly version.</summary>
    public static string CurrentVersion
        => Environment.GetEnvironmentVariable("ClickOnce_CurrentVersion")
           ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString()
           ?? "1.0.0.0";

    private static string StartupShortcutPath
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), ShortcutName);

    /// <summary>The Start menu shortcut ClickOnce creates; launching it keeps automatic updates working.</summary>
    private static string ClickOnceShortcutPath
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), PublisherFolder, ShortcutName);

    public static void SetStartWithWindows(bool enabled)
    {
        try
        {
            using RegistryKey? run = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            run?.DeleteValue(RunValueName, throwOnMissingValue: false);
            if (File.Exists(StartupShortcutPath))
                File.Delete(StartupShortcutPath);

            if (!enabled) return;

            if (File.Exists(ClickOnceShortcutPath))
                File.Copy(ClickOnceShortcutPath, StartupShortcutPath, overwrite: true);
            else if (Environment.ProcessPath is { } exe)
                run?.SetValue(RunValueName, $"\"{exe}\"");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Debug.WriteLine($"Changing start-with-Windows failed: {ex.Message}");
        }
    }

    /// <summary>Returns the latest published version, or null if it couldn't be read.</summary>
    public static async Task<Version?> GetLatestVersionAsync(CancellationToken token = default)
    {
        try
        {
            string xml = await Http.Client.GetStringAsync(DeploymentManifestUrl, token);
            XElement? identity = XDocument.Parse(xml).Descendants().FirstOrDefault(e => e.Name.LocalName == "assemblyIdentity");
            return Version.TryParse(identity?.Attribute("version")?.Value, out Version? version) ? version : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Xml.XmlException or TaskCanceledException)
        {
            Debug.WriteLine($"Update check failed: {ex.Message}");
            return null;
        }
    }
}
