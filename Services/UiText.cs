using System.ComponentModel;
using System.Globalization;
using System.Windows;

namespace VPM
{
    public sealed partial class UiText : INotifyPropertyChanged
    {
        public const string Chinese = "zh-CN";
        public const string English = "en";
        public const string SystemDefault = "system";
        public static UiText Current { get; } = new();
        public static bool IsChinese { get; private set; } = true;
        public string Language => IsChinese ? Chinese : English;
        public event PropertyChangedEventHandler PropertyChanged;
        private UiText() { }

        public static string Normalize(string preference) =>
            preference is English or SystemDefault ? preference : Chinese;

        public static string Resolve(string preference, CultureInfo systemCulture) =>
            Normalize(preference) == SystemDefault
                ? (systemCulture.TwoLetterISOLanguageName == "zh" ? Chinese : English)
                : Normalize(preference);

        public static string Get(string key)
        {
            var entry = Strings[key];
            return IsChinese ? entry.Chinese : entry.English;
        }

        // WPF Binding.StringFormat is not a dependency property.
        public static string SearchUpdateFormat => IsChinese
            ? "大小 {0} • 有可用更新 v{1} -> v{2}" : "Size: {0} • Update available v{1} -> v{2}";
        public static string SearchLocalFormat => IsChinese ? "大小 {0} • 本地" : "Size: {0} • Local";

        public static void Apply(string preference)
        {
            var resources = Application.Current.Resources;
            var next = Resolve(preference, CultureInfo.CurrentUICulture);
            if (next == Current.Language && resources.Contains("Ui.Settings")) return;

            IsChinese = next == Chinese;
            // Keep strings outside the merged dictionaries replaced on a theme change.
            foreach (var key in Strings.Keys)
                resources["Ui." + key] = Get(key);
            Current.PropertyChanged?.Invoke(Current, new PropertyChangedEventArgs(nameof(Language)));
        }
    }
}
