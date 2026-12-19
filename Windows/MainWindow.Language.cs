using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using VPM.Models;

namespace VPM
{
    public partial class MainWindow
    {
        private void UpdateLanguageMenu()
        {
            var preference = UiText.Normalize(_settingsManager.Settings.UiLanguage);
            foreach (var item in LanguageMenu.Items.OfType<MenuItem>())
                item.IsChecked = (string)item.Tag == preference;
        }

        private void SelectLanguage_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem { Tag: string preference }) return;
            var settings = _settingsManager.Settings;
            var previous = settings.UiLanguage;
            if (preference == previous)
            {
                UpdateLanguageMenu();
                return;
            }

            try
            {
                settings.UiLanguage = preference;
                _settingsManager.SaveSettingsImmediate();
            }
            catch (Exception ex)
            {
                settings.UiLanguage = previous;
                UpdateLanguageMenu();
                MessageBox.Show(this, ex.Message, UiText.Get("CouldNotSaveTheLanguagePreference"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            UpdateLanguageMenu();
            var oldLanguage = UiText.Current.Language;
            UiText.Apply(preference);
            if (oldLanguage == UiText.Current.Language) return;

            // Refresh generated labels without rebuilding the package list or changing selection.
            UpdateLinkedFiltersButtonState();
            RefreshScanStatusChrome();
            UpdatePackageButtonBar();
            UpdateDependenciesButtonBar();
            UpdateImageStatisticsDisplay();
            UpdateActiveFiltersPanel();
            UpdateVpbLookSearchTooltip();
            var vpb = _vpbToolbarState;
            ApplyVpbToolbarState(vpb.Installed, vpb.UpdateAvailable, vpb.Pinned, vpb.Version);
            if (_currentContentMode == "Packages")
            {
                var selected = PackageDataGrid.SelectedItems.OfType<PackageItem>().ToList();
                if (selected.Count == 0) PackageInfoTextBlock.Text = UiText.Get("NoPackagesSelected");
                else if (selected.Count == 1) DisplayPackageInfo(selected[0]);
                else if (selected.Count <= settings.MaxSafeSelection) DisplayMultiplePackageInfo(selected);
            }
            SetStatus(UiText.Get("LanguageChanged"));
        }

        private void UpdateVersionHeader()
        {
            var version = typeof(MainWindow).Assembly.GetName().Version;
            MenuButton.Header = $"☰ VPM {version?.ToString(3)}";
        }
    }
}
