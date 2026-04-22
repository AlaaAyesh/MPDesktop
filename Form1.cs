using System.Diagnostics;
using System.Drawing.Imaging;
using System.Net.Http;
using Microsoft.Web.WebView2.WinForms;

namespace AlMohasebPro.Desktop;

public partial class Form1 : Form
{
    private const string AppTitle = "المحاسب المحترف";
    private const string FrontendUrl = "http://localhost:5000";
    private const string ServerExeName = "Edary.HttpApi.Host.exe";
    private const string AppIconName = "mp.png";

    private readonly WebView2 _webView = new();
    private readonly Panel _splashPanel = new();
    private readonly Label _statusLabel = new();
    private readonly ProgressBar _progressBar = new();
    private Process? _serverProcess;
    private IntPtr _iconHandle = IntPtr.Zero;

    public Form1()
    {
        InitializeComponent();
        BuildUi();
        Shown += OnShownAsync;
    }

    private void BuildUi()
    {
        Text = AppTitle;
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1024, 720);

        ApplyPngIcon();

        _webView.Dock = DockStyle.Fill;
        _webView.Visible = false;
        Controls.Add(_webView);

        _splashPanel.Dock = DockStyle.Fill;
        _splashPanel.BackColor = Color.FromArgb(245, 248, 252);

        var titleLabel = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = 90,
            TextAlign = ContentAlignment.BottomCenter,
            Font = new Font("Segoe UI", 20, FontStyle.Bold),
            Text = AppTitle
        };

        _statusLabel.AutoSize = false;
        _statusLabel.Dock = DockStyle.Top;
        _statusLabel.Height = 60;
        _statusLabel.TextAlign = ContentAlignment.MiddleCenter;
        _statusLabel.Font = new Font("Segoe UI", 11, FontStyle.Regular);
        _statusLabel.Text = "جاري تجهيز التطبيق...";

        _progressBar.Style = ProgressBarStyle.Marquee;
        _progressBar.MarqueeAnimationSpeed = 25;
        _progressBar.Width = 380;
        _progressBar.Height = 12;
        _progressBar.Anchor = AnchorStyles.None;

        var progressHost = new Panel
        {
            Dock = DockStyle.Top,
            Height = 30
        };
        progressHost.Controls.Add(_progressBar);
        progressHost.Resize += (_, _) =>
        {
            _progressBar.Left = (progressHost.Width - _progressBar.Width) / 2;
            _progressBar.Top = (progressHost.Height - _progressBar.Height) / 2;
        };

        var spacing = new Panel { Dock = DockStyle.Top, Height = 180 };
        _splashPanel.Controls.Add(progressHost);
        _splashPanel.Controls.Add(_statusLabel);
        _splashPanel.Controls.Add(titleLabel);
        _splashPanel.Controls.Add(spacing);
        Controls.Add(_splashPanel);
    }

    private async void OnShownAsync(object? sender, EventArgs e)
    {
        try
        {
            UpdateStatus("جاري تشغيل السيرفر...");
            StartBackendServerIfNeeded();

            UpdateStatus("جاري الاتصال بالسيرفر المحلي...");
            var isServerReady = await WaitForServerAsync(TimeSpan.FromSeconds(90));
            if (!isServerReady)
            {
                MessageBox.Show(
                    "تعذر الوصول إلى السيرفر المحلي على http://localhost:5000",
                    AppTitle,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                Close();
                return;
            }

            UpdateStatus("جاري تحميل الواجهة...");
            await _webView.EnsureCoreWebView2Async();
            _webView.NavigationCompleted += OnNavigationCompleted;
            _webView.Source = new Uri(FrontendUrl);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"حدث خطأ أثناء تشغيل التطبيق:\n{ex.Message}",
                AppTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            Close();
        }
    }

    private void StartBackendServerIfNeeded()
    {
        var localBundledServerPath = Path.Combine(GetAppRootDirectory(), "backend", ServerExeName);
        var serverPath = File.Exists(localBundledServerPath)
            ? localBundledServerPath
            : FindPathInParents(ServerExeName, "publish");
        if (serverPath is null)
        {
            throw new FileNotFoundException("لم يتم العثور على ملف السيرفر.", ServerExeName);
        }

        var processStartInfo = new ProcessStartInfo
        {
            FileName = serverPath,
            WorkingDirectory = Path.GetDirectoryName(serverPath)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        var serverProcessName = Path.GetFileNameWithoutExtension(ServerExeName);
        if (Process.GetProcessesByName(serverProcessName).Any())
        {
            return;
        }

        try
        {
            _serverProcess = Process.Start(processStartInfo);
        }
        catch
        {
            // If another instance already occupies the port, continue and rely on readiness check.
        }
    }

    private async Task<bool> WaitForServerAsync(TimeSpan timeout)
    {
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        using var cts = new CancellationTokenSource(timeout);

        while (!cts.Token.IsCancellationRequested)
        {
            try
            {
                using var response = await httpClient.GetAsync(FrontendUrl, cts.Token);
                if (response.IsSuccessStatusCode)
                {
                    return true;
                }
            }
            catch
            {
                // Ignore while server is still booting.
            }

            await Task.Delay(1000, cts.Token);
        }

        return false;
    }

    private void OnNavigationCompleted(object? sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!e.IsSuccess)
        {
            UpdateStatus("تعذر تحميل الواجهة، جاري المحاولة...");
            _webView.Reload();
            return;
        }

        _ = EnsureScrollEnabledAsync();

        _splashPanel.Visible = false;
        _webView.Visible = true;
    }

    private async Task EnsureScrollEnabledAsync()
    {
        if (_webView.CoreWebView2 is null)
        {
            return;
        }

        const string forceScrollScript = """
            (() => {
                if (!document || !document.documentElement || !document.body) {
                    return;
                }
                document.documentElement.style.overflowY = 'auto';
                document.documentElement.style.overflowX = 'hidden';
                document.body.style.overflowY = 'auto';
                document.body.style.overflowX = 'hidden';
                document.body.style.webkitOverflowScrolling = 'touch';
            })();
            """;

        try
        {
            await _webView.CoreWebView2.ExecuteScriptAsync(forceScrollScript);
        }
        catch
        {
            // Ignore script injection errors and keep app running.
        }
    }

    private static string GetAppRootDirectory()
    {
        try
        {
            var processPath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(processPath))
            {
                var dir = Path.GetDirectoryName(processPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    return dir;
                }
            }
        }
        catch
        {
            // Fall back to base directory.
        }

        return AppContext.BaseDirectory;
    }

    private void ApplyPngIcon()
    {
        var iconPath = Path.Combine(GetAppRootDirectory(), AppIconName);
        if (!File.Exists(iconPath))
        {
            iconPath = FindPathInParents(AppIconName);
        }
        if (iconPath is null)
        {
            return;
        }

        using var bitmap = new Bitmap(iconPath);
        _iconHandle = bitmap.GetHicon();
        Icon = Icon.FromHandle(_iconHandle);
    }

    private static string? FindPathInParents(string fileName, string? intermediateFolder = null)
    {
        var currentDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        for (var level = 0; level < 10 && currentDirectory is not null; level++)
        {
            var candidate = intermediateFolder is null
                ? Path.Combine(currentDirectory.FullName, fileName)
                : Path.Combine(currentDirectory.FullName, intermediateFolder, fileName);

            if (File.Exists(candidate))
            {
                return candidate;
            }

            currentDirectory = currentDirectory.Parent;
        }

        return null;
    }

    private void UpdateStatus(string message)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => _statusLabel.Text = message);
            return;
        }

        _statusLabel.Text = message;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_iconHandle != IntPtr.Zero)
        {
            DestroyIcon(_iconHandle);
            _iconHandle = IntPtr.Zero;
        }

        base.OnFormClosing(e);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
