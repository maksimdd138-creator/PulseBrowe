using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PulseBrowe;

public partial class MainWindow : Window
{
    private const string StartUrl = "https://www.google.com/";
    private static Version CurrentVersion => typeof(MainWindow).Assembly.GetName().Version ?? new Version(1, 0, 0);
    private static string AppVersion => CurrentVersion.ToString(3);
    private static readonly HttpClient UpdateHttp = new();
    private CoreWebView2Environment? _environment;
    private readonly HashSet<WebView2> _fallbackTabs = new();
    private WebView2? CurrentBrowser => (BrowserTabs.SelectedItem as TabItem)?.Content as WebView2;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var dataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PulseBrowe", "WebView2");
            _environment = await CoreWebView2Environment.CreateAsync(userDataFolder: dataPath);
            await CreateTabAsync(StartUrl);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось запустить веб-движок.";
            MessageBox.Show($"Для работы Pulse Browe нужен Microsoft Edge WebView2 Runtime.\n\n{ex.Message}", "Ошибка запуска", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async System.Threading.Tasks.Task CreateTabAsync(string? url = null)
    {
        if (_environment is null) return;

        var browser = new WebView2();
        var title = new TextBlock { Text = "Новая вкладка", Width = 142, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 5, 0) };
        var close = new Button { Content = "×", Width = 25, Height = 25, Padding = new Thickness(0), Background = System.Windows.Media.Brushes.Transparent, Foreground = System.Windows.Media.Brushes.White, BorderThickness = new Thickness(0), FontSize = 17, Cursor = Cursors.Hand, ToolTip = "Закрыть вкладку" };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Children = { title, close } };
        var tab = new TabItem { Header = header, Content = browser, Tag = title };
        close.Click += (_, _) => CloseTab(tab);
        BrowserTabs.Items.Add(tab);
        BrowserTabs.SelectedItem = tab;

        await browser.EnsureCoreWebView2Async(_environment);
        browser.CoreWebView2.DocumentTitleChanged += (_, _) => Dispatcher.Invoke(() => UpdateTabTitle(tab));
        browser.CoreWebView2.SourceChanged += (_, _) => Dispatcher.Invoke(() => { if (CurrentBrowser == browser) UpdateAddress(); });
        browser.CoreWebView2.NavigationStarting += (_, _) => Dispatcher.Invoke(() => { if (CurrentBrowser == browser) StatusText.Text = "Загрузка страницы…"; });
        browser.CoreWebView2.NavigationCompleted += (_, args) => Dispatcher.Invoke(() =>
        {
            var isExternalAddress = Uri.TryCreate(browser.Source?.ToString(), UriKind.Absolute, out var pageUri) &&
                (pageUri.Scheme == Uri.UriSchemeHttp || pageUri.Scheme == Uri.UriSchemeHttps);
            if (!args.IsSuccess && isExternalAddress && _fallbackTabs.Add(browser))
            {
                browser.CoreWebView2.Navigate(GetNewTabPage());
                return;
            }

            if (CurrentBrowser == browser)
            {
                var returnedToFallback = args.IsSuccess && _fallbackTabs.Remove(browser);
                StatusText.Text = returnedToFallback
                    ? "Сайт недоступен: проверьте интернет или DNS. Повторите адрес через адресную строку."
                    : args.IsSuccess ? "Готово" : $"Не удалось загрузить страницу: {args.WebErrorStatus}";
                UpdateAddress(); UpdateButtons(); UpdateWindowTitle();
            }
            UpdateTabTitle(tab);
        });
        browser.CoreWebView2.HistoryChanged += (_, _) => Dispatcher.Invoke(() => { if (CurrentBrowser == browser) UpdateButtons(); });
        browser.CoreWebView2.NewWindowRequested += (_, args) =>
        {
            args.Handled = true;
            var newWindowUrl = args.Uri;
            Dispatcher.InvokeAsync(async () => await CreateTabAsync(newWindowUrl));
        };

        browser.CoreWebView2.Navigate(string.IsNullOrWhiteSpace(url) ? GetNewTabPage() : url);
        UpdateAddress(); UpdateButtons();
    }

    private static string GetNewTabPage()
    {
        var page = Path.Combine(AppContext.BaseDirectory, "PulseBroweHome.html");
        return File.Exists(page) ? new Uri(page).AbsoluteUri : StartUrl;
    }

    private void CloseTab(TabItem tab)
    {
        BrowserTabs.Items.Remove(tab);
        if (BrowserTabs.Items.Count == 0) _ = CreateTabAsync();
        else UpdateSelection();
    }

    private void AddTab_Click(object sender, RoutedEventArgs e) => _ = CreateTabAsync();
    private void BrowserTabs_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateSelection();

    private void UpdateSelection()
    {
        if (CurrentBrowser is null) return;
        UpdateAddress(); UpdateButtons(); UpdateWindowTitle();
    }

    private void UpdateTabTitle(TabItem tab)
    {
        if (tab.Tag is TextBlock label)
        {
            var browser = tab.Content as WebView2;
            var pageTitle = browser?.CoreWebView2?.DocumentTitle;
            label.Text = string.IsNullOrWhiteSpace(pageTitle) ? "Новая вкладка" : pageTitle;
            tab.ToolTip = label.Text;
        }
    }

    private void Go_Click(object sender, RoutedEventArgs e) => NavigateFromAddress();
    private void AddressBar_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { NavigateFromAddress(); e.Handled = true; }
    }

    private void NavigateFromAddress()
    {
        var input = AddressBar.Text.Trim();
        if (string.IsNullOrWhiteSpace(input) || CurrentBrowser?.CoreWebView2 is not { } core) return;
        string target;
        if (Uri.TryCreate(input, UriKind.Absolute, out var absolute) && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps)) target = absolute.ToString();
        else if (!input.Contains(' ') && input.Contains('.') && !input.StartsWith("?", StringComparison.Ordinal)) target = "https://" + input;
        else target = "https://www.google.com/search?q=" + Uri.EscapeDataString(input);
        core.Navigate(target);
    }

    private void Back_Click(object sender, RoutedEventArgs e) { if (CurrentBrowser?.CoreWebView2?.CanGoBack == true) CurrentBrowser.CoreWebView2.GoBack(); }
    private void Forward_Click(object sender, RoutedEventArgs e) { if (CurrentBrowser?.CoreWebView2?.CanGoForward == true) CurrentBrowser.CoreWebView2.GoForward(); }
    private void Refresh_Click(object sender, RoutedEventArgs e) => CurrentBrowser?.CoreWebView2?.Reload();
    private void Home_Click(object sender, RoutedEventArgs e) => CurrentBrowser?.CoreWebView2?.Navigate(StartUrl);

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        var repository = LoadUpdateRepository();
        if (string.IsNullOrWhiteSpace(repository))
        {
            var entered = Microsoft.VisualBasic.Interaction.InputBox(
                "Введи GitHub-ссылку вида github.com/имя/PulseBrowe или имя/PulseBrowe.\nСсылка сохранится для следующих проверок.",
                "Источник обновлений Pulse Browe");
            repository = NormalizeRepository(entered);
            if (repository is null) return;
            SaveUpdateRepository(repository);
        }

        try
        {
            StatusText.Text = "Проверяю GitHub Releases…";
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repository}/releases/latest");
            request.Headers.UserAgent.ParseAdd("PulseBrowe/1.0");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await UpdateHttp.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show(response.StatusCode == System.Net.HttpStatusCode.NotFound
                    ? "Не нашёл публичный релиз. Создай GitHub Release и прикрепи PulseBroweWindows.zip."
                    : $"GitHub вернул ошибку: {(int)response.StatusCode} {response.ReasonPhrase}",
                    "Pulse Browe — обновление", MessageBoxButton.OK, MessageBoxImage.Information);
                StatusText.Text = "Проверка обновлений завершена";
                return;
            }

            using var release = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = release.RootElement;
            var tag = root.GetProperty("tag_name").GetString() ?? "";
            var latestVersion = ParseReleaseVersion(tag);
            if (latestVersion is null || latestVersion <= CurrentVersion)
            {
                MessageBox.Show($"Установлена актуальная версия Pulse Browe {AppVersion}.", "Обновления", MessageBoxButton.OK, MessageBoxImage.Information);
                StatusText.Text = "Pulse Browe обновлён";
                return;
            }

            if (!root.TryGetProperty("assets", out var assets)) throw new InvalidDataException("В релизе нет списка файлов.");
            JsonElement updateAsset = default;
            foreach (var asset in assets.EnumerateArray())
                if (string.Equals(asset.GetProperty("name").GetString(), "PulseBroweWindows.zip", StringComparison.OrdinalIgnoreCase)) { updateAsset = asset; break; }
            if (updateAsset.ValueKind == JsonValueKind.Undefined)
                throw new InvalidDataException("В релизе не найден файл PulseBroweWindows.zip.");

            var downloadUrl = updateAsset.GetProperty("browser_download_url").GetString();
            var digest = updateAsset.TryGetProperty("digest", out var digestElement) ? digestElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(downloadUrl) || !Uri.TryCreate(downloadUrl, UriKind.Absolute, out var assetUri) || assetUri.Host != "github.com")
                throw new InvalidDataException("У релиза некорректная ссылка на архив.");

            var answer = MessageBox.Show($"Доступна версия {tag}. Скачать архив обновления?", "Pulse Browe — обновление", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) { StatusText.Text = "Обновление пропущено"; return; }

            StatusText.Text = "Скачиваю обновление…";
            var bytes = await UpdateHttp.GetByteArrayAsync(assetUri);
            if (!string.IsNullOrWhiteSpace(digest) && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            {
                var actual = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                if (!string.Equals(actual, digest[7..], StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Контрольная сумма архива обновления не совпала.");
            }

            var downloadFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "PulseBrowe");
            Directory.CreateDirectory(downloadFolder);
            var archivePath = Path.Combine(downloadFolder, $"PulseBrowe-{tag}.zip");
            await File.WriteAllBytesAsync(archivePath, bytes);
            StatusText.Text = $"Обновление {tag} скачано";
            if (MessageBox.Show($"Архив {tag} скачан в папку «Загрузки\\PulseBrowe».\nЗакрой Pulse Browe, распакуй архив поверх старой папки приложения и запусти PulseBrowe.exe. Открыть папку?", "Обновление скачано", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                Process.Start(new ProcessStartInfo(downloadFolder) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось проверить обновления";
            MessageBox.Show($"Проверка обновлений не удалась. Проверь подключение к интернету и адрес репозитория.\n\n{ex.Message}", "Pulse Browe — обновление", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static string? LoadUpdateRepository()
    {
        try
        {
            var file = GetUpdateSettingsPath();
            if (File.Exists(file))
            {
                using var json = JsonDocument.Parse(File.ReadAllText(file));
                return NormalizeRepository(json.RootElement.TryGetProperty("githubRepository", out var value) ? value.GetString() : null);
            }
        }
        catch { }
        return null;
    }

    private static void SaveUpdateRepository(string repository)
    {
        var file = GetUpdateSettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(new { githubRepository = repository }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string GetUpdateSettingsPath() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PulseBrowe", "settings.json");

    private static string? NormalizeRepository(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var input = value.Trim().TrimEnd('/');
        if (Uri.TryCreate(input.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? input : "https://" + input, UriKind.Absolute, out var uri))
        {
            if (!string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase)) return null;
            input = uri.AbsolutePath.Trim('/');
        }
        input = input.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? input[..^4] : input;
        var parts = input.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 && parts[0].All(c => char.IsLetterOrDigit(c) || c == '-') && parts[1].All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_')
            ? $"{parts[0]}/{parts[1]}" : null;
    }

    private static Version? ParseReleaseVersion(string tag)
    {
        var numeric = tag.Trim().TrimStart('v', 'V').Split('-', 2)[0];
        return Version.TryParse(numeric, out var parsed) ? parsed : null;
    }

    private void UpdateAddress() { if (CurrentBrowser?.Source is not null) AddressBar.Text = CurrentBrowser.Source.ToString(); }
    private void UpdateButtons()
    {
        BackButton.IsEnabled = CurrentBrowser?.CoreWebView2?.CanGoBack == true;
        ForwardButton.IsEnabled = CurrentBrowser?.CoreWebView2?.CanGoForward == true;
    }
    private void UpdateWindowTitle()
    {
        var pageTitle = CurrentBrowser?.CoreWebView2?.DocumentTitle;
        Title = string.IsNullOrWhiteSpace(pageTitle) ? "Pulse Browe" : $"{pageTitle} — Pulse Browe";
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            if (e.Key == Key.L) { AddressBar.Focus(); AddressBar.SelectAll(); e.Handled = true; return; }
            if (e.Key == Key.R) { CurrentBrowser?.CoreWebView2?.Reload(); e.Handled = true; return; }
            if (e.Key == Key.T) { _ = CreateTabAsync(); e.Handled = true; return; }
            if (e.Key == Key.W && BrowserTabs.SelectedItem is TabItem tab) { CloseTab(tab); e.Handled = true; return; }
        }
        if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0)
        {
            if (e.Key == Key.Left && CurrentBrowser?.CoreWebView2?.CanGoBack == true) CurrentBrowser.CoreWebView2.GoBack();
            else if (e.Key == Key.Right && CurrentBrowser?.CoreWebView2?.CanGoForward == true) CurrentBrowser.CoreWebView2.GoForward();
        }
        else if (e.Key == Key.F5) CurrentBrowser?.CoreWebView2?.Reload();
    }
}

