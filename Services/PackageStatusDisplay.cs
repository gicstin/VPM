using System;
using VPM.Services.Vpb;

namespace VPM.Services
{
    public static class PackageStatusDisplay
    {
        public static string ForUi(string status)
        {
            // Null Current (first populate) still uses whitelist labels. FileMove opts out.
            if (ScanControlService.Current?.IsWhitelistMode == false)
                return status;
            return status switch
            {
                "Loaded" => "Whitelisted",
                "Available" => "On-demand",
                _ => status
            };
        }

        public static string FromUi(string display)
        {
            if (string.Equals(display, "Whitelisted", StringComparison.OrdinalIgnoreCase)
                || string.Equals(display, "In scan", StringComparison.OrdinalIgnoreCase))
                return "Loaded";
            if (string.Equals(display, "On-demand", StringComparison.OrdinalIgnoreCase))
                return "Available";
            return display;
        }

        public static bool IsIncludeable(string status) =>
            status is "Available" or "On-demand";

        public static bool IsExcludable(string status) =>
            status is "Loaded" or "In scan" or "Whitelisted";

        public static bool UseWhitelistVerbs => ScanControlService.Current?.IsWhitelistMode == true;

        public static string IncludeVerb => UseWhitelistVerbs ? UiText.Get("Whitelist2") : UiText.Get("Load");
        public static string ExcludeVerb => UseWhitelistVerbs ? UiText.Get("Unlist") : UiText.Get("Unload");
        public static string IncludeDepsVerb => UseWhitelistVerbs ? UiText.Get("WhitelistDeps") : UiText.Get("LoadDeps2");

        public static string IncludeTooltip => UseWhitelistVerbs
            ? UiText.Get("WhitelistForVaMBootScan")
            : UiText.Get("LoadSelectedPackages");
        public static string ExcludeTooltip => UseWhitelistVerbs
            ? UiText.Get("UnlistFromVaMBootScanStaysOnDisk")
            : UiText.Get("UnloadSelectedPackages");
        public static string IncludeDepsTooltip => UseWhitelistVerbs
            ? UiText.Get("WhitelistPackageAndItsDependenciesForVaMBoot")
            : UiText.Get("LoadSelectedPackagesAndDependencies");
        public static string IncludeDepsRowTooltip => UseWhitelistVerbs
            ? UiText.Get("WhitelistSelectedDependenciesForVaMBootScan")
            : UiText.Get("LoadSelectedDependencies");
        public static string ExcludeDepsRowTooltip => UseWhitelistVerbs
            ? UiText.Get("UnlistSelectedDependenciesFromVaMBootScan")
            : UiText.Get("UnloadSelectedDependencies");
    }
}
