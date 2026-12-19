using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Reflection;
using System.Globalization;
using VPM;
using VPM.Services;
using VPM.Services.Vpb;

internal static class Program
{
    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    [STAThread]
    static void Main(string[] args)
    {
        var app = new App();
        app.InitializeComponent();
        var root = Directory.CreateTempSubdirectory("VPM-Sandbox-").FullName;
        Console.WriteLine(root);
        var addon = Path.Combine(root, "AddonPackages");
        var repo = Path.Combine(root, "VaM Box");
        var cache = Path.Combine(root, "cache");
        var relative = Path.Combine("场景文件", "示例", "TestAuthor.TestScene.1.var");
        string source = Path.Combine(repo, relative), loaded = Path.Combine(addon, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(source));
        Directory.CreateDirectory(cache);
        Directory.CreateDirectory(addon);
        using (var zip = ZipFile.Open(source, ZipArchiveMode.Create))
        {
            using var writer = new StreamWriter(zip.CreateEntry("meta.json").Open());
            writer.Write("{\"creatorName\":\"TestAuthor\",\"packageName\":\"TestScene\",\"licenseType\":\"CC BY\",\"contentList\":[],\"dependencies\":{}}");
        }
        var path = Path.Combine(root, "VPM.json");
        var settings = new SettingsManager(path);
        settings.Settings.SelectedFolder = root;
        settings.Settings.CheckForAppUpdates = false;
        settings.Settings.CacheFolder = cache;
        settings.Settings.VarRepositoryFolder = repo;
        settings.SaveSettingsImmediate();
        var saved = new SettingsManager(path);
        Check(saved.Settings.VarRepositoryFolder == repo, "repository setting survives restart");
        using var images = new ImageManager(cache, null);
        using var files = new PackageFileManager(root, images, repo);
        using var packages = new PackageManager(cache, images.PreviewImageIndex, files);
        var scan = packages.ScanVarFilesAsync(addon, repo).GetAwaiter().GetResult();
        Check(scan.available.Single() == source && scan.installed.Count == 0, "nested repository scan");
        packages.UpdatePackageMappingFast(scan.installed, scan.available);
        var filter = new FilterManager { RepositoryFolder = repo };
        Check(filter.GetSubfolderCounts(packages.PackageMetadata).ContainsKey("场景文件/示例"), "subfolder filter");
        var control = new ScanControlService(root, saved.Settings, packages, files);
        Check(!control.IsWhitelistMode, "custom repository is not consolidated");
        var result = files.LoadPackageAsync("TestAuthor.TestScene.1").GetAwaiter().GetResult();
        Check(result.success && File.Exists(loaded) && !File.Exists(source), "load " + result.error);
        Directory.CreateDirectory(Path.GetDirectoryName(source));
        File.WriteAllText(source, "independent copy");
        var collision = files.UnloadPackageAsync("TestAuthor.TestScene.1").GetAwaiter().GetResult();
        Check(!collision.success && File.Exists(loaded) && File.ReadAllText(source) == "independent copy", "keep both copies on conflict");
        File.Delete(source);
        result = files.UnloadPackageAsync("TestAuthor.TestScene.1").GetAwaiter().GetResult();
        Check(result.success && File.Exists(source) && !File.Exists(loaded), "unload " + result.error);
        Check(!Directory.Exists(Path.Combine(root, "AllPackages")), "no implicit default repository");
        if (args.Length == 2)
        {
            var actual = packages.ScanVarFilesAsync(args[0], args[1]).GetAwaiter().GetResult();
            Console.WriteLine($"Read-only scan: {actual.installed.Count} installed, {actual.available.Count} available (including archives)");
            Check(actual.available.Count(p => p.StartsWith(args[1] + "\\")) == Directory.EnumerateFiles(args[1], "*.var", SearchOption.AllDirectories).Count(), "repository file count");
        }
        UiScaleService.Initialize();
        var main = new MainWindow(saved);
        var menu = (MenuItem)main.FindName("MenuButton");
        var validate = typeof(PackageManager).Assembly.GetType("VPM.Services.VarRepository").GetMethod("Validate");
        if (args.Length == 2) validate.Invoke(null, new object[]{Path.GetDirectoryName(args[0]), args[1]});
        foreach (string bad in new [] { addon, root, Path.Combine(root,"missing") })
        {
            try { validate.Invoke(null, new object[]{root, bad}); throw new Exception("unsafe path accepted"); }
            catch (TargetInvocationException ex) when (ex.InnerException is IOException) { }
        }
        Check(true, "path validation");
        var sub = menu.Items.OfType<MenuItem>().Single(item => item.Header.ToString().Contains("仓库设置"));
        Check(sub.Items.Count == 3 && sub.Items[1].ToString().Contains("选择全部 VAR"), "localized repository settings");
        Check(menu.Items.OfType<MenuItem>().Any(item => item.Header.ToString().Contains("显示设置")), "localized main menu");
        var language = (MenuItem)main.FindName("LanguageMenu");
        var settingsMenu = (MenuItem)main.FindName("SettingsMenu");
        Check(language.Parent == settingsMenu && language.Items.Count == 3, "Settings > Language menu");
        Check(UiText.Resolve("system", new CultureInfo("zh-HK")) == "zh-CN" &&
              UiText.Resolve("system", new CultureInfo("de-DE")) == "en", "system language fallback");
        void Select(string tag)
        {
            var choices = language.Items.OfType<MenuItem>().ToList();
            var choice = choices.Single(i => (string)i.Tag == tag);
            choice.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, choice));
            Check(choices.Single(i => i.IsChecked) == choice, "selected language " + tag);
        }
        saved.Settings.PackageSearchText = "TestAuthor";
        var archive = new ConfirmArchiveWindow(1, repo, 2);
        Select("en");
        Check(settingsMenu.Header.ToString().Contains("Settings") &&
              sub.Header.ToString().Contains("Repository Settings") &&
              archive.Title.Contains("Archive"), "live English menu and dialog");
        Check(LocalizedLabelConverter.Label("Available") == "Available" &&
              PackageStatusDisplay.IncludeVerb.Contains("Load"), "English filter and action labels");
        var restored = new SettingsManager(path);
        Check(restored.Settings.UiLanguage == "en" && restored.Settings.VarRepositoryFolder == repo &&
              restored.Settings.PackageSearchText == "TestAuthor", "language persistence preserves library and search");
        restored.Dispose();
        Select("en");
        Select("system");
        Check(UiText.Current.Language == UiText.Resolve("system", CultureInfo.CurrentUICulture), "follow Windows");
        Select("zh-CN");
        Check(sub.Header.ToString().Contains("仓库设置") && LocalizedLabelConverter.Label("Available") == "可用" &&
              archive.Title.Contains("归档"), "live Chinese menu, dialog and filters");
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var manager = typeof(MainWindow).GetField("_packageFileManager", flags);
        Check(((PackageFileManager)manager.GetValue(main)).RepositoryFolder == repo, "main window bound to configured folder");
        saved.Settings.VarRepositoryFolder = "";
        typeof(MainWindow).GetMethod("InitializePackageFileManager", flags).Invoke(main, new object[]{true});
        Check(((PackageFileManager)manager.GetValue(main)).RepositoryFolder == Path.Combine(root, "AllPackages"), "reset to default");
        var dialogs = new Window[] {
            new VPM.Windows.UpdateOverviewWindow(), new ConfirmArchiveWindow(1, repo, 2),
            new BatchSubfolderSelectionWindow(new(), repo), new DuplicateFixConfirmationWindow(new(), new()),
            new VPM.Windows.VpbManagerWindow(root, saved)
        };
        Check(dialogs.All(d => !string.IsNullOrWhiteSpace(d.Title)), "secondary windows initialize");
        Console.WriteLine("PASS smoke suite");
    }
}
