using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Sub2ApiDesktop
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try
            {
                new Application().Run(new MainWindow());
            }
            catch (Exception exception)
            {
                var path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup-error.log");
                File.WriteAllText(path, exception.ToString());
                MessageBox.Show(exception.ToString(), "Sub2API 桌面端启动错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    internal sealed class Result
    {
        public int Code;
        public string Out;
        public string Error;
    }

    internal sealed class Upstream
    {
        public string Name;
        public decimal Price;
        public string Rate;
        public string Luna;
        public string Probe;
    }

    internal sealed class LoginState
    {
        public string AccessToken;
        public string RefreshToken;
        public string TempToken;
        public string UserEmail;
        public bool IsAdmin;
    }
 
    public sealed class MainWindow : Window
    {
        private readonly string root;
        private readonly string runtimeRoot;
        private readonly string apiBase = "http://127.0.0.1:18473";
        private readonly string health = "http://127.0.0.1:18473/health";
        private readonly Brush panel = new SolidColorBrush(Color.FromRgb(13, 45, 78));
        private readonly Brush border = new SolidColorBrush(Color.FromRgb(38, 88, 132));
        private readonly Brush text = new SolidColorBrush(Color.FromRgb(235, 247, 255));
        private readonly Brush muted = new SolidColorBrush(Color.FromRgb(139, 178, 211));
        private readonly Brush cyan = new SolidColorBrush(Color.FromRgb(55, 169, 235));
        private readonly Brush pink = new SolidColorBrush(Color.FromRgb(106, 190, 255));
        private readonly ContentControl pages = new ContentControl();
        private UIElement homePage;
        private UIElement loginPage;
        private UIElement upstreamsPage;
        private UIElement configPage;
        private UIElement logPage;
        private readonly StackPanel upstreamList = new StackPanel();
        private readonly TextBox logs = new TextBox();
        private readonly TextBlock status = new TextBlock();
        private readonly TextBlock detail = new TextBlock();
        private readonly TextBlock containers = new TextBlock();
        private readonly TextBlock healthText = new TextBlock();
        private readonly Ellipse statusDot = new Ellipse { Width = 13, Height = 13 };
        private readonly Button start;
        private readonly Button stop;
        private readonly Button refresh;
        private readonly Button navHome;
        private readonly Button navLogin;
        private readonly Button navUpstreams;
        private readonly Button navConfig;
        private readonly Button navLogs;
        private readonly TextBox emailInput = new TextBox();
        private readonly PasswordBox passwordInput = new PasswordBox();
        private readonly TextBox totpInput = new TextBox();
        private readonly TextBlock loginState = new TextBlock();
        private readonly Button loginButton;
        private readonly DispatcherTimer timer;
        private LoginState session;
        private bool busy;
        private bool refreshing;

        public MainWindow()
        {
            root = FindRoot();
            runtimeRoot = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sub2API");
            EnsureRuntimeLayout();
            Title = "Sub2API 星轨桌面端";
            Width = 1180;
            Height = 760;
            MinWidth = Width;
            MinHeight = Height;
            MaxWidth = Width;
            MaxHeight = Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(5, 22, 44));
            FontFamily = new FontFamily("Microsoft YaHei UI");
            FontSize = 13;

            var shell = new Grid();
            shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(205) });
            shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
            Content = shell;
            shell.Children.Add(Hero());

            var body = new Grid { Background = new SolidColorBrush(Color.FromRgb(5, 22, 44)) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(body, 1);
            shell.Children.Add(body);

            var side = new Border { Background = new SolidColorBrush(Color.FromRgb(5, 20, 42)), Padding = new Thickness(18, 22, 18, 18) };
            var sideStack = new StackPanel();
            sideStack.Children.Add(T("STAR ROUTE", 11, pink, FontWeights.Bold));
            sideStack.Children.Add(T("桌面控制台", 19, text, FontWeights.Bold, new Thickness(0, 4, 0, 24)));
            sideStack.Children.Add(T("控制中心", 11, muted, FontWeights.Normal, new Thickness(4, 0, 0, 8)));
            navHome = Nav("总览", ShowHome);
            navLogin = Nav("账户登录", ShowLogin);
            navUpstreams = Nav("上游与路由", ShowUpstreams);
            navConfig = Nav("配置中心", ShowConfig);
            navLogs = Nav("运行日志", ShowLogs);
            sideStack.Children.Add(navHome);
            sideStack.Children.Add(navLogin);
            sideStack.Children.Add(navUpstreams);
            sideStack.Children.Add(navConfig);
            sideStack.Children.Add(navLogs);
            sideStack.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.FromRgb(27, 65, 101)), Margin = new Thickness(0, 22, 0, 18) });
            sideStack.Children.Add(T("当前工作目录", 11, muted, FontWeights.Normal, new Thickness(4, 0, 0, 6)));
            sideStack.Children.Add(T(string.IsNullOrEmpty(root) ? "未找到项目" : root, 11, text, FontWeights.Normal, new Thickness(4, 0, 0, 22), TextWrapping.Wrap));
            var sideNote = new Border { Background = new SolidColorBrush(Color.FromRgb(10, 40, 72)), BorderBrush = new SolidColorBrush(Color.FromRgb(36, 91, 143)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(13), Padding = new Thickness(12) };
            sideNote.Child = T("桌面端可完成登录、价格路由和服务管理；点击统一 API 地址可在浏览器中打开网关。", 11, new SolidColorBrush(Color.FromRgb(180, 214, 241)), FontWeights.Normal, new Thickness(0), TextWrapping.Wrap);
            sideStack.Children.Add(sideNote);
            side.Child = sideStack;
            Grid.SetColumn(side, 0);
            body.Children.Add(side);

            var main = new Border { Background = new SolidColorBrush(Color.FromRgb(7, 28, 53)), Padding = new Thickness(26, 18, 26, 18), Child = pages };
            Grid.SetColumn(main, 1);
            body.Children.Add(main);

            var footer = new Border { Background = new SolidColorBrush(Color.FromRgb(3, 15, 31)), Padding = new Thickness(24, 0, 24, 0) };
            footer.Child = T("Sub2API Desktop · 本地网关控制台 · Docker 服务由桌面端统一管理", 11, muted, FontWeights.Normal);
            Grid.SetRow(footer, 2);
            shell.Children.Add(footer);

            statusDot.Fill = new SolidColorBrush(Color.FromRgb(129, 169, 204));
            start = Button("✦  启动服务", cyan, Brushes.White, delegate { StartService(false); });
            stop = Button("◼  停止服务", new SolidColorBrush(Color.FromRgb(22, 65, 107)), text, delegate { StopService(); });
            refresh = Button("↻  刷新状态", new SolidColorBrush(Color.FromRgb(18, 61, 104)), text, delegate { RefreshAll(false); });
            loginButton = Button("进入控制台", cyan, Brushes.White, delegate { Login(); });

            ShowHome();
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            timer.Tick += async delegate { await RefreshAll(false); };
            Loaded += async delegate
            {
                timer.Start();
                await RefreshAll(true);
                if (!string.IsNullOrEmpty(root)) await StartService(true);
            };
            Closed += delegate { timer.Stop(); };
        }

        private void EnsureRuntimeLayout()
        {
            try
            {
                var folders = new[] { "data", System.IO.Path.Combine("data", "postgres"), System.IO.Path.Combine("data", "garnet"), System.IO.Path.Combine("data", "backups"), "logs", "runtime", "secrets", "versions" };
                foreach (var folder in folders) Directory.CreateDirectory(System.IO.Path.Combine(runtimeRoot, folder));
                var configPath = System.IO.Path.Combine(runtimeRoot, "runtime.json");
                if (!File.Exists(configPath))
                {
                    File.WriteAllText(configPath, "{\r\n  \"run_mode\": \"standard\",\r\n  \"api_base_url\": \"http://127.0.0.1:18473\"\r\n}\r\n", Encoding.UTF8);
                }
            }
            catch { }
        }
        private static string FindRoot()
        {
            var current = AppDomain.CurrentDomain.BaseDirectory;
            for (var i = 0; i < 8 && !string.IsNullOrEmpty(current); i++)
            {
                if (File.Exists(System.IO.Path.Combine(current, "deploy", "docker-compose.local.yml")) &&
                    File.Exists(System.IO.Path.Combine(current, "deploy", "docker-compose.unified.yml"))) return current;
                var parent = Directory.GetParent(current);
                current = parent == null ? null : parent.FullName;
            }
            return string.Empty;
        }

        private UIElement Hero()
        {
            var hero = new Grid { Background = new LinearGradientBrush(Color.FromRgb(8, 44, 92), Color.FromRgb(24, 91, 160), 0) };
            Grid.SetRow(hero, 0);
            hero.Children.Add(new Ellipse { Width = 390, Height = 390, Fill = new SolidColorBrush(Color.FromArgb(54, 44, 141, 224)), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -160, -80, 0) });
            hero.Children.Add(new Ellipse { Width = 250, Height = 150, Fill = new SolidColorBrush(Color.FromArgb(42, 73, 151, 255)), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 60, -80) });
            var stars = new Canvas { IsHitTestVisible = false };
            foreach (var p in new[] { new Point(610, 33), new Point(670, 78), new Point(752, 28), new Point(839, 54), new Point(920, 18) })
            {
                var s = T("✦", 15, new SolidColorBrush(Color.FromRgb(217, 239, 255)), FontWeights.Bold);
                Canvas.SetLeft(s, p.X);
                Canvas.SetTop(s, p.Y);
                stars.Children.Add(s);
            }
            hero.Children.Add(stars);
            var copy = new StackPanel { Margin = new Thickness(38, 30, 0, 0) };
            copy.Children.Add(T("Sub2API 星轨桌面端", 30, Brushes.White, FontWeights.Bold));
            copy.Children.Add(T("一键唤醒你的多上游 AI 网关", 15, new SolidColorBrush(Color.FromRgb(220, 241, 255)), FontWeights.Normal, new Thickness(3, 12, 0, 0)));
            copy.Children.Add(T("价格优先  ·  Luna 自动筛选  ·  故障自动切换", 13, pink, FontWeights.Bold, new Thickness(3, 20, 0, 0)));
            hero.Children.Add(copy);
            var image = new Image { Width = 166, Height = 166, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 18, 102, 0), IsHitTestVisible = false };
            var imagePath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "character-blue-moon.png");
            if (!File.Exists(imagePath)) imagePath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "sub2api-mascot.png");
            if (File.Exists(imagePath))
            {
                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    image.Source = bitmap;
                }
                catch { }
            }
            hero.Children.Add(image);
            return hero;
        }

        private UIElement Home()
        {
            var page = new Grid();
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(128) });
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(74) });
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var statusCard = Card();
            var statusGrid = new Grid { Margin = new Thickness(20, 16, 20, 16) };
            statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
            statusGrid.Children.Add(statusDot);
            var statusBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            status.Text = "等待检查";
            status.FontSize = 20;
            status.FontWeight = FontWeights.Bold;
            status.Foreground = text;
            detail.Text = "桌面端正在读取服务状态";
            detail.FontSize = 12;
            detail.Foreground = muted;
            statusBox.Children.Add(status);
            statusBox.Children.Add(detail);
            Grid.SetColumn(statusBox, 1);
            statusGrid.Children.Add(statusBox);
            var endpoint = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            endpoint.Children.Add(T("统一 API 地址", 11, muted, FontWeights.Normal));
            endpoint.Children.Add(ApiEndpointLink());
            Grid.SetColumn(endpoint, 2);
            statusGrid.Children.Add(endpoint);
            statusCard.Child = statusGrid;
            Grid.SetRow(statusCard, 0);
            page.Children.Add(statusCard);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 0) };
            actions.Children.Add(start);
            actions.Children.Add(stop);
            actions.Children.Add(refresh);
            actions.Children.Add(Button("▣  项目目录", new SolidColorBrush(Color.FromRgb(18, 61, 104)), text, delegate { OpenFolder(); }));
            Grid.SetRow(actions, 1);
            page.Children.Add(actions);

            var details = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            details.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            details.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            details.RowDefinitions.Add(new RowDefinition { Height = new GridLength(140) });
            details.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var containerCard = Card();
            var containerBox = new StackPanel { Margin = new Thickness(18) };
            containerBox.Children.Add(T("Docker 服务", 14, text, FontWeights.Bold));
            containers.Text = "等待读取";
            containers.FontSize = 24;
            containers.FontWeight = FontWeights.Bold;
            containers.Foreground = cyan;
            containers.Margin = new Thickness(0, 14, 0, 3);
            containerBox.Children.Add(containers);
            containerBox.Children.Add(T("sub2api · postgres · redis", 12, muted, FontWeights.Normal));
            containerCard.Child = containerBox;
            details.Children.Add(containerCard);

            var healthCard = Card();
            var healthBox = new StackPanel { Margin = new Thickness(18) };
            healthBox.Children.Add(T("网关健康检查", 14, text, FontWeights.Bold));
            healthText.Text = "等待检查";
            healthText.FontSize = 24;
            healthText.FontWeight = FontWeights.Bold;
            healthText.Foreground = pink;
            healthText.Margin = new Thickness(0, 14, 0, 3);
            healthBox.Children.Add(healthText);
            healthBox.Children.Add(T("健康状态来自 /health，不会打开网页", 12, muted, FontWeights.Normal));
            healthCard.Child = healthBox;
            Grid.SetColumn(healthCard, 1);
            details.Children.Add(healthCard);

            var routeCard = Card();
            routeCard.Child = T("✦ 路由策略\n\n倍率越低越优先；请求 Luna 时自动排除不支持 Luna 或不健康的上游；流式响应开始前遇到故障会自动切换备用上游。", 13, new SolidColorBrush(Color.FromRgb(199, 226, 248)), FontWeights.Normal, new Thickness(18), TextWrapping.Wrap);
            Grid.SetRow(routeCard, 1);
            details.Children.Add(routeCard);
            var securityCard = Card();
            securityCard.Child = T("✦ 数据安全\n\n桌面端只执行本地 Docker Compose 命令。上游密钥不会显示在桌面列表中，日志展示会对常见密钥字段做脱敏。", 13, new SolidColorBrush(Color.FromRgb(199, 226, 248)), FontWeights.Normal, new Thickness(18), TextWrapping.Wrap);
            Grid.SetColumn(securityCard, 1);
            Grid.SetRow(securityCard, 1);
            details.Children.Add(securityCard);
            Grid.SetRow(details, 2);
            page.Children.Add(details);
            return page;
        }

        private UIElement Upstreams()
        {
            var page = new Grid();
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(60) });
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            head.Children.Add(T("上游与价格路由", 22, text, FontWeights.Bold));
            var reload = Button("↻  刷新", new SolidColorBrush(Color.FromRgb(18, 61, 104)), text, delegate { LoadUpstreams(); });
            reload.Width = 110;
            Grid.SetColumn(reload, 1);
            head.Children.Add(reload);
            page.Children.Add(head);

            var card = Card();
            var dock = new DockPanel();
            var header = Row("上游", "倍率", "倍率来源", "Luna", "探测状态", true);
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 8, 0, 8), Content = upstreamList };
            dock.Children.Add(scroll);
            card.Child = dock;
            Grid.SetRow(card, 1);
            page.Children.Add(card);
            return page;
        }

        private UIElement LoginPage()
        {
            var page = new Grid();
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(74) });
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            page.Children.Add(T("账户登录", 22, text, FontWeights.Bold));

            var card = Card();
            var stack = new StackPanel { Margin = new Thickness(30, 28, 30, 28), MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Left };
            stack.Children.Add(T("管理员和普通用户使用同一套 Sub2API 认证接口。", 13, muted, FontWeights.Normal));
            stack.Children.Add(T("邮箱", 12, muted, FontWeights.Bold, new Thickness(0, 24, 0, 6)));
            emailInput.Height = 40;
            emailInput.Padding = new Thickness(12, 0, 12, 0);
            emailInput.Foreground = text;
            emailInput.Background = new SolidColorBrush(Color.FromRgb(8, 37, 68));
            emailInput.BorderBrush = border;
            emailInput.BorderThickness = new Thickness(1);
            stack.Children.Add(emailInput);
            stack.Children.Add(T("密码", 12, muted, FontWeights.Bold, new Thickness(0, 16, 0, 6)));
            passwordInput.Height = 40;
            passwordInput.Padding = new Thickness(12, 0, 12, 0);
            passwordInput.Foreground = text;
            passwordInput.Background = new SolidColorBrush(Color.FromRgb(8, 37, 68));
            passwordInput.BorderBrush = border;
            passwordInput.BorderThickness = new Thickness(1);
            stack.Children.Add(passwordInput);
            stack.Children.Add(T("TOTP 验证码（启用二次验证时填写）", 12, muted, FontWeights.Bold, new Thickness(0, 16, 0, 6)));
            totpInput.Height = 40;
            totpInput.Padding = new Thickness(12, 0, 12, 0);
            totpInput.Foreground = text;
            totpInput.Background = new SolidColorBrush(Color.FromRgb(8, 37, 68));
            totpInput.BorderBrush = border;
            totpInput.BorderThickness = new Thickness(1);
            totpInput.Visibility = session != null && !string.IsNullOrEmpty(session.TempToken) ? Visibility.Visible : Visibility.Collapsed;
            stack.Children.Add(totpInput);
            loginState.Text = session == null ? "服务启动后即可登录。未配置 SMTP 不影响正常登录。" : (string.IsNullOrEmpty(session.TempToken) ? "当前已登录：" + session.UserEmail : "请输入 TOTP 验证码完成登录。");
            loginState.Foreground = muted;
            loginState.TextWrapping = TextWrapping.Wrap;
            loginState.Margin = new Thickness(0, 18, 0, 14);
            stack.Children.Add(loginState);
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            actions.Children.Add(loginButton);
            actions.Children.Add(Button("退出登录", new SolidColorBrush(Color.FromRgb(18, 61, 104)), text, delegate { Logout(); }));
            stack.Children.Add(actions);
            stack.Children.Add(T("安全提示：密码和 Token 只在内存中使用，不写入运行日志。", 11, new SolidColorBrush(Color.FromRgb(157, 196, 226)), FontWeights.Normal, new Thickness(0, 22, 0, 0), TextWrapping.Wrap));
            card.Child = stack;
            Grid.SetRow(card, 1);
            page.Children.Add(card);
            return page;
        }

        private UIElement ConfigPage()
        {
            var page = new Grid();
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(74) });
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            page.Children.Add(T("配置中心", 22, text, FontWeights.Bold));

            var card = Card();
            var stack = new StackPanel { Margin = new Thickness(28) };
            stack.Children.Add(T("安全导出与本地运行目录", 16, text, FontWeights.Bold));
            stack.Children.Add(T("默认导出只包含上游名称、协议可见元数据、价格、Luna 状态和运行规则，不包含上游密钥、密码、JWT、TOTP 或 API Key 明文。", 13, muted, FontWeights.Normal, new Thickness(0, 12, 0, 22), TextWrapping.Wrap));
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            actions.Children.Add(Button("导出安全配置", cyan, Brushes.White, delegate { ExportSafeConfig(); }));
            actions.Children.Add(Button("打开运行目录", new SolidColorBrush(Color.FromRgb(18, 61, 104)), text, delegate { OpenRuntimeFolder(); }));
            stack.Children.Add(actions);
            stack.Children.Add(T("导出内容", 13, text, FontWeights.Bold, new Thickness(0, 28, 0, 8)));
            stack.Children.Add(T("manifest.json · upstreams.json · models.json · pricing.json · routes.json · groups.json · settings.json · README.txt", 12, new SolidColorBrush(Color.FromRgb(187, 218, 241)), FontWeights.Normal, new Thickness(0), TextWrapping.Wrap));
            stack.Children.Add(T("运行模式", 13, text, FontWeights.Bold, new Thickness(0, 24, 0, 8)));
            stack.Children.Add(T("standard（桌面端固定使用，不接受 simple 模式）", 12, cyan, FontWeights.Bold));
            stack.Children.Add(T("完整迁移包和 Linux 远程部署向导将在此基础上继续接入。", 11, new SolidColorBrush(Color.FromRgb(157, 196, 226)), FontWeights.Normal, new Thickness(0, 30, 0, 0), TextWrapping.Wrap));
            card.Child = stack;
            Grid.SetRow(card, 1);
            page.Children.Add(card);
            return page;
        }

        private UIElement LogPage()
        {
            var page = new Grid();
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(60) });
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            head.Children.Add(T("运行日志", 22, text, FontWeights.Bold));
            var reload = Button("↻  刷新日志", new SolidColorBrush(Color.FromRgb(18, 61, 104)), text, delegate { LoadLogs(); });
            reload.Width = 145;
            Grid.SetColumn(reload, 1);
            head.Children.Add(reload);
            page.Children.Add(head);
            var card = Card();
            logs.Margin = new Thickness(16);
            logs.AcceptsReturn = true;
            logs.IsReadOnly = true;
            logs.TextWrapping = TextWrapping.NoWrap;
            logs.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            logs.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            logs.Background = new SolidColorBrush(Color.FromRgb(3, 17, 34));
            logs.Foreground = new SolidColorBrush(Color.FromRgb(220, 241, 255));
            logs.BorderThickness = new Thickness(0);
            logs.FontFamily = new FontFamily("Consolas");
            logs.FontSize = 12;
            card.Child = logs;
            Grid.SetRow(card, 1);
            page.Children.Add(card);
            return page;
        }

        private void ShowHome() { ShowPage(ref homePage, Home, navHome); }
        private void ShowLogin() { ShowPage(ref loginPage, LoginPage, navLogin); }
        private void ShowUpstreams() { ShowPage(ref upstreamsPage, Upstreams, navUpstreams); LoadUpstreams(); }
        private void ShowConfig() { ShowPage(ref configPage, ConfigPage, navConfig); }
        private void ShowLogs() { ShowPage(ref logPage, LogPage, navLogs); LoadLogs(); }

        private void ShowPage(ref UIElement page, Func<UIElement> pageFactory, Button selected)
        {
            if (page == null) page = pageFactory();
            pages.Content = page;
            Select(selected);
        }

        private void Select(Button chosen)
        {
            foreach (var b in new[] { navHome, navLogin, navUpstreams, navConfig, navLogs })
            {
                b.Background = b == chosen ? new SolidColorBrush(Color.FromRgb(25, 101, 170)) : Brushes.Transparent;
                b.Foreground = b == chosen ? Brushes.White : muted;
            }
        }

        private async Task Login()
        {
            if (busy) return;
            var email = emailInput.Text == null ? string.Empty : emailInput.Text.Trim();
            var password = passwordInput.Password ?? string.Empty;
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                loginState.Text = "请输入邮箱和密码。";
                return;
            }
            loginButton.IsEnabled = false;
            loginState.Text = "正在登录，请稍候…";
            try
            {
                Result result;
                if (session != null && !string.IsNullOrEmpty(session.TempToken))
                {
                    var totp = totpInput.Text == null ? string.Empty : totpInput.Text.Trim();
                    if (string.IsNullOrEmpty(totp)) throw new InvalidOperationException("请输入 TOTP 验证码。");
                    var twoFactorBody = "{\"temp_token\":\"" + JsonEscape(session.TempToken) + "\",\"totp_code\":\"" + JsonEscape(totp) + "\"}";
                    result = await PostJson(apiBase + "/api/v1/auth/login/2fa", twoFactorBody, null);
                }
                else
                {
                    var requestBody = "{\"email\":\"" + JsonEscape(email) + "\",\"password\":\"" + JsonEscape(password) + "\"}";
                    result = await PostJson(apiBase + "/api/v1/auth/login", requestBody, null);
                }
                if (result.Code < 200 || result.Code >= 300)
                {
                    throw new InvalidOperationException(ReadJsonString(result.Out, "message") ?? "登录失败，请检查服务状态和账号密码。");
                }
                if (ReadJsonBool(result.Out, "requires_2fa"))
                {
                    session = new LoginState { TempToken = ReadJsonString(result.Out, "temp_token"), UserEmail = email };
                    totpInput.Visibility = Visibility.Visible;
                    loginState.Text = "账号已验证，请输入 TOTP 验证码完成登录。";
                    return;
                }
                var accessToken = ReadJsonString(result.Out, "access_token");
                if (string.IsNullOrEmpty(accessToken)) throw new InvalidOperationException("登录响应中没有 access_token。");
                session = new LoginState
                {
                    AccessToken = accessToken,
                    RefreshToken = ReadJsonString(result.Out, "refresh_token"),
                    UserEmail = ReadJsonString(result.Out, "email") ?? email,
                    IsAdmin = Regex.IsMatch(result.Out ?? string.Empty, "\\\"is_admin\\\"\\s*:\\s*true", RegexOptions.IgnoreCase) || Regex.IsMatch(result.Out ?? string.Empty, "\\\"role\\\"\\s*:\\s*\\\"admin\\\"", RegexOptions.IgnoreCase)
                };
                totpInput.Visibility = Visibility.Collapsed;
                loginState.Text = "登录成功 · " + (session.IsAdmin ? "管理员工作区" : "用户工作区");
                Append("登录成功：" + session.UserEmail + "。密码和 Token 未写入日志。", false);
            }
            catch (Exception exception)
            {
                loginState.Text = "登录失败：" + Clean(exception.Message);
                Append("账户登录失败：" + exception.Message, true);
            }
            finally
            {
                loginButton.IsEnabled = true;
            }
        }

        private void Logout()
        {
            session = null;
            totpInput.Text = string.Empty;
            totpInput.Visibility = Visibility.Collapsed;
            loginState.Text = "已退出登录。服务启动后即可再次登录。";
            Append("已退出桌面端登录会话。", false);
        }

        private async Task ExportSafeConfig()
        {
            if (session == null || !session.IsAdmin)
            {
                MessageBox.Show("请先使用管理员账号登录后再导出配置。", "需要管理员权限", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "导出 Sub2API 安全配置",
                Filter = "Sub2API 安全配置 (*.zip)|*.zip",
                FileName = "sub2api-config-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip",
                AddExtension = true,
                OverwritePrompt = true
            };
            if (dialog.ShowDialog() != true) return;
            var staging = System.IO.Path.Combine(runtimeRoot, "runtime", "safe-export-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(staging);
                var rows = await ReadUpstreams();
                File.WriteAllText(System.IO.Path.Combine(staging, "manifest.json"), BuildSafeManifest(), Encoding.UTF8);
                File.WriteAllText(System.IO.Path.Combine(staging, "upstreams.json"), BuildUpstreamsJson(rows), Encoding.UTF8);
                File.WriteAllText(System.IO.Path.Combine(staging, "models.json"), "[]\r\n", Encoding.UTF8);
                File.WriteAllText(System.IO.Path.Combine(staging, "pricing.json"), "[]\r\n", Encoding.UTF8);
                File.WriteAllText(System.IO.Path.Combine(staging, "routes.json"), "[]\r\n", Encoding.UTF8);
                File.WriteAllText(System.IO.Path.Combine(staging, "groups.json"), "[]\r\n", Encoding.UTF8);
                File.WriteAllText(System.IO.Path.Combine(staging, "settings.json"), "{\r\n  \"run_mode\": \"standard\",\r\n  \"api_base_url\": \"" + apiBase + "\"\r\n}\r\n", Encoding.UTF8);
                File.WriteAllText(System.IO.Path.Combine(staging, "README.txt"), "这是 Sub2API 安全配置包。\r\n不包含上游明文密钥、SMTP 密码、OAuth Secret、支付密钥、用户密码、JWT Secret、TOTP Secret 或 API Key 明文。\r\n导入前请先备份当前配置，并在管理员界面确认冲突项。\r\n", Encoding.UTF8);
                if (File.Exists(dialog.FileName)) File.Delete(dialog.FileName);
                ZipFile.CreateFromDirectory(staging, dialog.FileName, CompressionLevel.Fastest, false);
                Append("安全配置已导出：" + dialog.FileName, false);
                MessageBox.Show("安全配置导出完成。导出包不包含明文密钥。", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception exception)
            {
                Append("安全配置导出失败：" + exception.Message, true);
                MessageBox.Show("导出失败：" + Clean(exception.Message), "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch { }
            }
        }

        private string BuildSafeManifest()
        {
            return "{\r\n" +
                "  \"format\": \"sub2api-safe-config\",\r\n" +
                "  \"schema_version\": 1,\r\n" +
                "  \"generated_at\": \"" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "\",\r\n" +
                "  \"includes_sensitive_data\": false,\r\n" +
                "  \"run_mode\": \"standard\"\r\n" +
                "}\r\n";
        }

        private static string BuildUpstreamsJson(List<Upstream> rows)
        {
            var result = new StringBuilder();
            result.AppendLine("[");
            if (rows != null)
            {
                for (var i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    result.Append("  {\"name\":\"").Append(JsonEscape(row.Name)).Append("\",\"price\":").Append(row.Price.ToString("0.000000", CultureInfo.InvariantCulture));
                    result.Append(",\"rate_source\":\"").Append(JsonEscape(row.Rate)).Append("\",\"luna\":\"").Append(JsonEscape(row.Luna)).Append("\",\"probe\":\"").Append(JsonEscape(row.Probe)).Append("\"}");
                    if (i + 1 < rows.Count) result.Append(",");
                    result.AppendLine();
                }
            }
            result.AppendLine("]");
            return result.ToString();
        }

        private void OpenRuntimeFolder()
        {
            EnsureRuntimeLayout();
            Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = Quote(runtimeRoot), UseShellExecute = true });
        }

        private async Task<Result> PostJson(string url, string body, string bearerToken)
        {
            return await Task.Run(delegate
            {
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = "POST";
                request.ContentType = "application/json";
                request.Accept = "application/json";
                request.Timeout = 15000;
                request.ReadWriteTimeout = 15000;
                if (!string.IsNullOrEmpty(bearerToken)) request.Headers["Authorization"] = "Bearer " + bearerToken;
                var bytes = Encoding.UTF8.GetBytes(body ?? string.Empty);
                using (var stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
                try
                {
                    using (var response = (HttpWebResponse)request.GetResponse())
                    using (var reader = new StreamReader(response.GetResponseStream()))
                    {
                        return new Result { Code = (int)response.StatusCode, Out = reader.ReadToEnd(), Error = string.Empty };
                    }
                }
                catch (WebException exception)
                {
                    var response = exception.Response as HttpWebResponse;
                    if (response != null)
                    {
                        using (response)
                        using (var reader = new StreamReader(response.GetResponseStream()))
                        {
                            return new Result { Code = (int)response.StatusCode, Out = reader.ReadToEnd(), Error = exception.Message };
                        }
                    }
                    return new Result { Code = 0, Out = string.Empty, Error = exception.Message };
                }
            });
        }

        private static string ReadJsonString(string payload, string key)
        {
            if (string.IsNullOrEmpty(payload)) return null;
            var pattern = "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"([^\"]*)\"";
            var match = Regex.Match(payload, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            return match.Success ? match.Groups[1].Value : null;
        }

        private static bool ReadJsonBool(string payload, string key)
        {
            if (string.IsNullOrEmpty(payload)) return false;
            return Regex.IsMatch(payload, "\"" + Regex.Escape(key) + "\"\\s*:\\s*true", RegexOptions.IgnoreCase);
        }

        private static string JsonEscape(string value)
        {
            if (value == null) return string.Empty;
            return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private async Task StartService(bool automatic)
        {
            if (busy || string.IsNullOrEmpty(root)) return;
            busy = true;
            Actions(false);
            SetStatus("正在启动", "正在连接 Docker Desktop…", Color.FromRgb(247, 174, 64));
            Append(automatic ? "桌面端启动，开始自动唤醒服务。" : "准备执行 Docker Compose 启动命令。", false);
            try
            {
                await EnsureDockerReady();
                var result = await Docker(Compose("up -d --build"), 240000);
                if (result.Code != 0) throw new InvalidOperationException("Docker Compose 启动失败，请确认 Docker Desktop 正常运行。" + SafeError(result));
                Append("容器已启动，等待网关健康检查。", false);
                var ready = await WaitHealth();
                SetStatus(ready ? "服务在线" : "启动中", ready ? "网关、数据库与缓存已就绪" : "容器已启动，健康检查仍未完成", ready ? Color.FromRgb(42, 196, 147) : Color.FromRgb(247, 174, 64));
                Append(ready ? "Sub2API 已就绪。" : "服务仍在启动，可稍后刷新状态。", false);
                await RefreshAll(false);
            }
            catch (Exception e)
            {
                SetStatus("启动失败", "请检查 Docker Desktop 和项目配置", Color.FromRgb(235, 103, 137));
                Append(e.Message, true);
            }
            finally { busy = false; Actions(true); }
        }

        private async Task EnsureDockerReady()
        {
            var probe = await Docker("info --format \"{{.ServerVersion}}\"", 15000);
            if (probe.Code == 0) return;

            var dockerDesktop = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Docker", "Docker", "Docker Desktop.exe");
            if (!File.Exists(dockerDesktop))
            {
                throw new InvalidOperationException("Docker Desktop \u672a\u8fd0\u884c\uff0c\u5e76\u4e14\u672a\u627e\u5230\u5b89\u88c5\u7a0b\u5e8f\uff1a" + dockerDesktop);
            }

            SetStatus("\u6b63\u5728\u542f\u52a8 Docker", "\u6b63\u5728\u7b49\u5f85 Docker Desktop \u5f15\u64ce\u5c31\u7eea\u2026", Color.FromRgb(247, 174, 64));
            Append("Docker \u5f15\u64ce\u672a\u8fd0\u884c\uff0c\u6b63\u5728\u81ea\u52a8\u542f\u52a8 Docker Desktop\u3002", false);
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = dockerDesktop,
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }
            catch (Exception e)
            {
                throw new InvalidOperationException("\u65e0\u6cd5\u542f\u52a8 Docker Desktop\uff1a" + e.Message);
            }

            for (var i = 0; i < 90; i++)
            {
                await Task.Delay(2000);
                probe = await Docker("info --format \"{{.ServerVersion}}\"", 15000);
                if (probe.Code == 0)
                {
                    Append("Docker Desktop \u5df2\u5c31\u7eea\uff0c\u5f00\u59cb\u542f\u52a8 Sub2API\u3002", false);
                    return;
                }
            }

            throw new TimeoutException("\u7b49\u5f85 Docker Desktop \u5c31\u7eea\u8d85\u65f6\uff0c\u8bf7\u6253\u5f00 Docker Desktop \u68c0\u67e5\u542f\u52a8\u72b6\u6001\u3002");
        }

        private async Task StopService()
        {
            if (busy || string.IsNullOrEmpty(root)) return;
            busy = true;
            Actions(false);
            SetStatus("正在停止", "正在停止 Sub2API 容器…", Color.FromRgb(247, 174, 64));
            Append("正在停止服务（不会删除数据）。", false);
            try
            {
                var result = await Docker(Compose("stop"), 90000);
                if (result.Code != 0) throw new InvalidOperationException("Docker Compose 停止失败。" + SafeError(result));
                SetStatus("服务已停止", "数据和配置仍然保留在项目目录", Color.FromRgb(129, 169, 204));
                Append("服务已停止，数据未被删除。", false);
                await RefreshAll(false);
            }
            catch (Exception e)
            {
                SetStatus("停止失败", "请检查 Docker Desktop 状态", Color.FromRgb(235, 103, 137));
                Append(e.Message, true);
            }
            finally { busy = false; Actions(true); }
        }

        private async Task RefreshAll(bool first)
        {
            if (refreshing || string.IsNullOrEmpty(root)) return;
            refreshing = true;
            try
            {
                var c = Containers();
                var h = IsHealthy();
                var u = ReadUpstreams();
                var l = ReadLogs();
                await Task.WhenAll(c, h, u, l);
                Apply(await c, await h);
                Render(await u);
                logs.Text = await l;
                logs.CaretIndex = logs.Text.Length;
                logs.ScrollToEnd();
            }
            catch (Exception e)
            {
                if (first) Append("首次读取状态失败：" + e.Message, true);
            }
            finally { refreshing = false; }
        }

        private async Task LoadUpstreams()
        {
            try { Render(await ReadUpstreams()); }
            catch (Exception e) { Append("读取上游列表失败：" + e.Message, true); }
        }

        private async Task LoadLogs()
        {
            try
            {
                logs.Text = await ReadLogs();
                logs.CaretIndex = logs.Text.Length;
                logs.ScrollToEnd();
            }
            catch (Exception e) { Append("读取日志失败：" + e.Message, true); }
        }

        private void Apply(string value, bool ok)
        {
            var count = value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
            containers.Text = count == 0 ? "未运行" : count + " 个容器";
            healthText.Text = ok ? "正常" : "未就绪";
            healthText.Foreground = ok ? cyan : pink;
            if (!busy) SetStatus(ok ? "服务在线" : (count > 0 ? "正在启动" : "服务未启动"), ok ? "网关、数据库与缓存已就绪" : (count > 0 ? "容器已运行，等待健康检查" : "点击“启动服务”唤醒 Sub2API"), ok ? Color.FromRgb(42, 196, 147) : Color.FromRgb(129, 169, 204));
        }

        private async Task<string> Containers()
        {
            var r = await Docker("ps --filter name=sub2api --format \"{{.Names}}|{{.Status}}\"", 12000);
            return r.Code == 0 ? r.Out : string.Empty;
        }

        private async Task<bool> IsHealthy()
        {
            return await Task.Run(delegate
            {
                HttpWebResponse response = null;
                try
                {
                    var request = (HttpWebRequest)WebRequest.Create(health);
                    request.Timeout = 3000;
                    response = (HttpWebResponse)request.GetResponse();
                    return (int)response.StatusCode >= 200 && (int)response.StatusCode < 300;
                }
                catch { return false; }
                finally { if (response != null) response.Close(); }
            });
        }

        private async Task<bool> WaitHealth()
        {
            for (var i = 0; i < 45; i++)
            {
                if (await IsHealthy()) return true;
                await Task.Delay(1000);
            }
            return false;
        }

        private async Task<List<Upstream>> ReadUpstreams()
        {
            var q = "SELECT replace(name, '|', '/') || '|' || COALESCE(rate_multiplier::text, '1') || '|' || COALESCE(notes, '') || '|' || COALESCE(extra::text, '{}') FROM accounts WHERE type = 'upstream' ORDER BY rate_multiplier ASC NULLS LAST, id ASC;";
            var r = await Docker("exec -i sub2api-postgres psql -U sub2api -d sub2api -At -F \"|\" -c " + Quote(q), 20000);
            var rows = new List<Upstream>();
            if (r.Code != 0) return rows;
            foreach (var line in r.Out.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = line.Split(new[] { '|' }, 4);
                if (p.Length < 4) continue;
                decimal price;
                if (!decimal.TryParse(p[1].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out price)) price = 1m;
                var meta = p[3];
                var luna = Regex.IsMatch(meta, "\\\"luna_models\\\"\\s*:\\s*\\[\\s*\\\"") || meta.IndexOf("\"luna\"", StringComparison.OrdinalIgnoreCase) >= 0;
                var auto = p[2].IndexOf("rate source: auto", StringComparison.OrdinalIgnoreCase) >= 0 || Regex.IsMatch(meta, "\\\"upstream_billing_rate_sync_enabled\\\"\\s*:\\s*true", RegexOptions.IgnoreCase);
                rows.Add(new Upstream { Name = p[0].Trim(), Price = price, Rate = auto ? "自动" : "手动", Luna = luna ? "支持" : "未探测", Probe = meta.IndexOf("unsupported", StringComparison.OrdinalIgnoreCase) >= 0 ? "手动维护" : "已探测" });
            }
            return rows;
        }

        private async Task<string> ReadLogs()
        {
            var r = await Docker(Compose("logs --tail=120 sub2api"), 20000);
            return r.Code == 0 ? Clean(r.Out) : Clean(r.Error);
        }

        private async Task<Result> Docker(string args, int timeout)
        {
            return await Task.Run(delegate
            {
                var info = new ProcessStartInfo { FileName = "docker.exe", Arguments = args, WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                info.EnvironmentVariables["RUN_MODE"] = "standard";
                using (var p = new Process { StartInfo = info })
                {
                    try { if (!p.Start()) throw new InvalidOperationException("无法启动 docker.exe。"); }
                    catch (Exception e) { throw new InvalidOperationException("无法启动 Docker Desktop 命令：" + e.Message); }
                    var output = p.StandardOutput.ReadToEndAsync();
                    var error = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(timeout))
                    {
                        try { p.Kill(); } catch { }
                        throw new TimeoutException("Docker 命令执行超时。");
                    }
                    Task.WaitAll(output, error);
                    return new Result { Code = p.ExitCode, Out = output.Result, Error = error.Result };
                }
            });
        }

        private string Compose(string tail)
        {
            return "compose --env-file " + Quote("deploy/.env") + " -f " + Quote("deploy/docker-compose.local.yml") + " -f " + Quote("deploy/docker-compose.unified.yml") + " " + tail;
        }

        private static string Quote(string value)
        {
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        private static string SafeError(Result r)
        {
            var value = Clean(r.Error).Trim().Replace("\r", " ").Replace("\n", " ");
            return string.IsNullOrEmpty(value) ? string.Empty : " " + value;
        }

        private static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var result = Regex.Replace(value, @"(?im)(api[-_]?key|authorization|token|secret|password)\s*[:=]\s*[^\s,;]+", "$1=[已脱敏]");
            result = Regex.Replace(result, @"sk-[A-Za-z0-9_\-]{8,}", "[已脱敏]");
            return result.Replace("\u001b[", "[");
        }

        private void Render(List<Upstream> rows)
        {
            upstreamList.Children.Clear();
            if (rows == null || rows.Count == 0)
            {
                upstreamList.Children.Add(T("暂时没有读到上游配置。服务启动后点击刷新。", 13, muted, FontWeights.Normal, new Thickness(18, 28, 18, 28)));
                return;
            }
            for (var i = 0; i < rows.Count; i++)
            {
                var row = Row(rows[i].Name, rows[i].Price.ToString("0.0000", CultureInfo.InvariantCulture), rows[i].Rate, rows[i].Luna, rows[i].Probe, false);
                row.Background = i % 2 == 0 ? new SolidColorBrush(Color.FromRgb(12, 49, 86)) : Brushes.Transparent;
                upstreamList.Children.Add(row);
            }
        }

        private Grid Row(string name, string price, string rate, string luna, string probe, bool header)
        {
            var row = new Grid { Height = header ? 36 : 44 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
            var b = header ? muted : text;
            var w = header ? FontWeights.Normal : FontWeights.Bold;
            Cell(row, name, 0, b, w);
            Cell(row, price, 1, header ? b : pink, w);
            Cell(row, rate, 2, rate == "自动" ? cyan : new SolidColorBrush(Color.FromRgb(247, 174, 64)), w);
            Cell(row, luna, 3, luna == "支持" ? cyan : muted, w);
            Cell(row, probe, 4, probe == "已探测" ? cyan : new SolidColorBrush(Color.FromRgb(247, 174, 64)), w);
            return row;
        }

        private static void Cell(Grid row, string value, int column, Brush brush, FontWeight weight)
        {
            var cell = new TextBlock { Text = value, Foreground = brush, FontWeight = weight, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 4, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(cell, column);
            row.Children.Add(cell);
        }

        private void SetStatus(string title, string message, Color color)
        {
            status.Text = title;
            detail.Text = message;
            statusDot.Fill = new SolidColorBrush(color);
        }

        private void Append(string message, bool error)
        {
            logs.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + (error ? "[错误] " : string.Empty) + Clean(message) + Environment.NewLine);
            logs.CaretIndex = logs.Text.Length;
            logs.ScrollToEnd();
        }

        private void Actions(bool enabled)
        {
            start.IsEnabled = enabled;
            stop.IsEnabled = enabled;
            refresh.IsEnabled = enabled;
        }

        private TextBlock ApiEndpointLink()
        {
            var block = new TextBlock { Margin = new Thickness(0, 4, 0, 0) };
            var link = new Hyperlink(new Run(apiBase))
            {
                NavigateUri = new Uri(apiBase),
                Foreground = cyan,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                ToolTip = "\u5728\u6d4f\u89c8\u5668\u4e2d\u6253\u5f00\u7edf\u4e00 API \u5730\u5740"
            };
            link.RequestNavigate += delegate(object sender, RequestNavigateEventArgs e) { OpenApiAddress(); e.Handled = true; };
            block.Inlines.Add(link);
            return block;
        }

        private void OpenApiAddress()
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = apiBase, UseShellExecute = true });
            }
            catch (Exception e)
            {
                Append("\u6253\u5f00\u7edf\u4e00 API \u5730\u5740\u5931\u8d25\uff1a" + e.Message, true);
            }
        }

        private void OpenFolder()
        {
            if (Directory.Exists(root)) Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = Quote(root), UseShellExecute = true });
        }

        private Border Card()
        {
            return new Border { Background = panel, BorderBrush = border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 12, 12) };
        }

        private Button Button(string value, Brush background, Brush foreground, RoutedEventHandler click)
        {
            var b = new Button { Content = value, Background = background, Foreground = foreground, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(0), Height = 42, MinWidth = 112, Margin = new Thickness(0, 0, 10, 0), Padding = new Thickness(18, 0, 18, 0), FontSize = 13, FontWeight = FontWeights.Bold, Cursor = Cursors.Hand, Focusable = false };
            var template = new ControlTemplate(typeof(Button));
            var br = new FrameworkElementFactory(typeof(Border));
            br.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            br.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            br.AppendChild(cp);
            template.VisualTree = br;
            b.Template = template;
            b.Click += click;
            return b;
        }

        private Button Nav(string value, Action action)
        {
            var b = Button(value, Brushes.Transparent, muted, delegate { action(); });
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Height = 44;
            b.Width = 184;
            b.MinWidth = 0;
            b.Margin = new Thickness(0, 2, 0, 2);
            b.Padding = new Thickness(17, 0, 0, 0);
            return b;
        }

        private static TextBlock T(string value, double size, Brush foreground, FontWeight weight, Thickness? margin = null, TextWrapping wrapping = TextWrapping.NoWrap)
        {
            return new TextBlock { Text = value, FontSize = size, Foreground = foreground, FontWeight = weight, VerticalAlignment = VerticalAlignment.Center, TextWrapping = wrapping, Margin = margin ?? new Thickness(0) };
        }
    }
}
