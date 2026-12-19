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

        public static string IncludeVerb => UseWhitelistVerbs ? "✅ 加入白名单" : "📥 加载";
        public static string ExcludeVerb => UseWhitelistVerbs ? "🚫 移出白名单" : "📤 卸载";
        public static string IncludeDepsVerb => UseWhitelistVerbs ? "✅ 含依赖加入白名单" : "📥 加载含依赖";

        public static string IncludeTooltip => UseWhitelistVerbs
            ? "加入 VaM 启动扫描白名单"
            : "加载所选包";
        public static string ExcludeTooltip => UseWhitelistVerbs
            ? "从启动扫描移除，文件仍保留在磁盘上，按需加载"
            : "卸载所选包";
        public static string IncludeDepsTooltip => UseWhitelistVerbs
            ? "将包和依赖加入启动扫描白名单"
            : "加载所选包及其依赖";
        public static string IncludeDepsRowTooltip => UseWhitelistVerbs
            ? "将所选依赖加入启动扫描白名单"
            : "加载所选依赖";
        public static string ExcludeDepsRowTooltip => UseWhitelistVerbs
            ? "将所选依赖移出启动扫描白名单"
            : "卸载所选依赖";
    }
}
