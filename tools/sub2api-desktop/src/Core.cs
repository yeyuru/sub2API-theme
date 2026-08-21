using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sub2ApiDesktop
{
    internal sealed class ApiCallException : Exception
    {
        public int StatusCode { get; private set; }
        public string ErrorCode { get; private set; }

        public ApiCallException(int statusCode, string errorCode, string message) : base(message)
        {
            StatusCode = statusCode;
            ErrorCode = errorCode ?? string.Empty;
        }
    }

    internal sealed class ApiSession
    {
        public string AccessToken;
        public string RefreshToken;
        public string Email;
        public string DisplayName;
        public bool IsAdmin;
        public DateTime LoginAt;
    }

    internal sealed class CredentialRecord
    {
        public string Email { get; set; }
        public string Password { get; set; }
        public string RefreshToken { get; set; }
    }

    internal sealed class LocalSettings
    {
        public string RememberedEmail { get; set; }
        public bool RememberEmail { get; set; }
        public bool RememberPassword { get; set; }
        public bool AutoLogin { get; set; }
        public bool AutoStartServices { get; set; }
        public bool AutoStartDocker { get; set; }
        public bool StartMinimized { get; set; }
        public int LogLines { get; set; }
        public int RefreshSeconds { get; set; }

        public static LocalSettings Defaults()
        {
            return new LocalSettings
            {
                RememberedEmail = string.Empty,
                RememberEmail = true,
                RememberPassword = false,
                AutoLogin = false,
                AutoStartServices = true,
                AutoStartDocker = true,
                StartMinimized = false,
                LogLines = 200,
                RefreshSeconds = 15
            };
        }
    }

    internal sealed class ContainerRow
    {
        public string Name { get; set; }
        public string State { get; set; }
        public string Status { get; set; }
        public string Ports { get; set; }
    }

    internal sealed class ApiKeyRow
    {
        public long Id { get; set; }
        public string Name { get; set; }
        public string MaskedKey { get; set; }
        public string FullKey { get; set; }
        public string Group { get; set; }
        public string Status { get; set; }
        public decimal Quota { get; set; }
        public decimal Used { get; set; }
        public string Expiry { get; set; }
        public string LastUsed { get; set; }
        public string LastIp { get; set; }
        public int Rate5h { get; set; }
        public int Rate1d { get; set; }
        public int Rate7d { get; set; }
        public string IpWhitelist { get; set; }
        public string IpBlacklist { get; set; }
    }

    internal sealed class UsageRow
    {
        public long Id { get; set; }
        public string CreatedAt { get; set; }
        public string Model { get; set; }
        public string Protocol { get; set; }
        public string ApiKey { get; set; }
        public long InputTokens { get; set; }
        public long OutputTokens { get; set; }
        public decimal Cost { get; set; }
        public long DurationMs { get; set; }
        public string Status { get; set; }
        public string Error { get; set; }
    }

    internal sealed class UpstreamRow
    {
        public long Id { get; set; }
        public string Name { get; set; }
        public string Platform { get; set; }
        public string Type { get; set; }
        public string BaseUrl { get; set; }
        public string Status { get; set; }
        public decimal Price { get; set; }
        public string PriceSource { get; set; }
        public string Luna { get; set; }
        public int Priority { get; set; }
        public decimal Weight { get; set; }
        public string Health { get; set; }
        public string LastError { get; set; }
        public IDictionary<string, object> Source { get; set; }
    }

    internal sealed class AdminUserRow
    {
        public long Id { get; set; }
        public string Email { get; set; }
        public string Username { get; set; }
        public string Role { get; set; }
        public string Status { get; set; }
        public decimal Balance { get; set; }
        public int Concurrency { get; set; }
        public string Group { get; set; }
        public string LastUsed { get; set; }
        public string CreatedAt { get; set; }
        public IDictionary<string, object> Source { get; set; }
    }

    internal sealed class RouteCandidateRow
    {
        public int Rank { get; set; }
        public string Name { get; set; }
        public string Platform { get; set; }
        public decimal Price { get; set; }
        public int Priority { get; set; }
        public decimal Weight { get; set; }
        public string Luna { get; set; }
        public string Health { get; set; }
        public string Result { get; set; }
        public string Reason { get; set; }
    }

    internal static class AppPaths
    {
        public const string ApiBase = "http://127.0.0.1:18473";
        public const string HealthUrl = "http://127.0.0.1:18473/health";

        public static string RuntimeRoot
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sub2API"); }
        }

        public static string SettingsPath { get { return Path.Combine(RuntimeRoot, "runtime", "desktop-settings.json"); } }
        public static string CredentialsPath { get { return Path.Combine(RuntimeRoot, "secrets", "login.bin"); } }
        public static string LogDirectory { get { return Path.Combine(RuntimeRoot, "logs"); } }
        public static string BackupDirectory { get { return Path.Combine(RuntimeRoot, "data", "backups"); } }

        public static void Ensure()
        {
            foreach (var folder in new[]
            {
                RuntimeRoot, Path.Combine(RuntimeRoot, "runtime"), Path.Combine(RuntimeRoot, "secrets"),
                LogDirectory, BackupDirectory, Path.Combine(RuntimeRoot, "diagnostics")
            }) Directory.CreateDirectory(folder);
        }

        public static string FindProjectRoot()
        {
            var current = AppDomain.CurrentDomain.BaseDirectory;
            for (var i = 0; i < 9 && !string.IsNullOrEmpty(current); i++)
            {
                if (File.Exists(Path.Combine(current, "deploy", "docker-compose.local.yml")) &&
                    File.Exists(Path.Combine(current, "deploy", "docker-compose.unified.yml"))) return current;
                var parent = Directory.GetParent(current);
                current = parent == null ? null : parent.FullName;
            }
            return string.Empty;
        }
    }

    internal static class Json
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 128 };

        public static string Serialize(object value) { return Serializer.Serialize(value); }
        public static object Deserialize(string value) { return string.IsNullOrWhiteSpace(value) ? null : Serializer.DeserializeObject(value); }

        public static IDictionary<string, object> Object(object value)
        {
            return value as IDictionary<string, object>;
        }

        public static IList List(object value)
        {
            var list = value as IList;
            if (list != null) return list;
            var dict = Object(value);
            if (dict == null) return new object[0];
            foreach (var key in new[] { "items", "list", "records", "data", "users", "accounts", "keys", "models", "groups", "channels", "errors", "logs" })
            {
                object candidate;
                if (dict.TryGetValue(key, out candidate) && candidate is IList) return (IList)candidate;
            }
            return new object[0];
        }

        public static object Value(IDictionary<string, object> value, params string[] keys)
        {
            if (value == null) return null;
            foreach (var key in keys)
            {
                object result;
                if (value.TryGetValue(key, out result)) return result;
            }
            return null;
        }

        public static IDictionary<string, object> Dict(IDictionary<string, object> value, params string[] keys)
        {
            return Object(Value(value, keys));
        }

        public static string String(IDictionary<string, object> value, params string[] keys)
        {
            var raw = Value(value, keys);
            if (raw == null) return string.Empty;
            return Convert.ToString(raw, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        public static bool Bool(IDictionary<string, object> value, params string[] keys)
        {
            var raw = Value(value, keys);
            if (raw == null) return false;
            bool result;
            if (bool.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), out result)) return result;
            decimal number;
            return decimal.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out number) && number != 0;
        }

        public static long Long(IDictionary<string, object> value, params string[] keys)
        {
            var raw = Value(value, keys);
            long result;
            return raw != null && long.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out result) ? result : 0;
        }

        public static int Int(IDictionary<string, object> value, params string[] keys)
        {
            var result = Long(value, keys);
            return result > int.MaxValue ? int.MaxValue : result < int.MinValue ? int.MinValue : (int)result;
        }

        public static decimal Decimal(IDictionary<string, object> value, params string[] keys)
        {
            var raw = Value(value, keys);
            decimal result;
            return raw != null && decimal.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out result) ? result : 0;
        }

        public static string JoinList(object raw)
        {
            var list = raw as IList;
            if (list == null) return string.Empty;
            var values = new List<string>();
            foreach (var item in list) values.Add(Convert.ToString(item, CultureInfo.InvariantCulture));
            return string.Join(", ", values.ToArray());
        }

        public static object Unwrap(string payload)
        {
            var parsed = Deserialize(payload);
            var root = Object(parsed);
            if (root == null) return parsed;
            object codeValue;
            if (root.TryGetValue("code", out codeValue))
            {
                var code = Convert.ToString(codeValue, CultureInfo.InvariantCulture);
                if (code != "0") throw new ApiCallException(200, code, String(root, "message", "error"));
                object data;
                return root.TryGetValue("data", out data) ? data : null;
            }
            return parsed;
        }

        public static IList Items(object data) { return List(data); }

        public static string Query(IDictionary<string, string> values)
        {
            if (values == null || values.Count == 0) return string.Empty;
            var parts = new List<string>();
            foreach (var pair in values)
            {
                if (string.IsNullOrWhiteSpace(pair.Value)) continue;
                parts.Add(Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value));
            }
            return parts.Count == 0 ? string.Empty : "?" + string.Join("&", parts.ToArray());
        }
    }

    internal static class SecretFilter
    {
        public static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            value = Regex.Replace(value, @"(?i)bearer\s+[A-Za-z0-9._\-]+", "Bearer [\u5df2\u8131\u654f]");
            value = Regex.Replace(value, @"(?im)([""']?(?:api[-_]?key|authorization|access_token|refresh_token|token|secret|password|cookie)[""']?\s*[:=]\s*)(?:""[^""]*""|'[^']*'|[^\s,;]+)", "$1\"[\u5df2\u8131\u654f]\"");
            value = Regex.Replace(value, @"(?i)\b(https?|postgres(?:ql)?|redis)://[^@\s:/]+:[^@\s]+@", "$1://[\u5df2\u8131\u654f]@");
            var result = Regex.Replace(value, @"(?im)(api[-_]?key|authorization|access_token|refresh_token|token|secret|password|cookie)\s*[:=]\s*[^\s,;\""']+", "$1=[已脱敏]");
            result = Regex.Replace(result, @"(?i)bearer\s+[A-Za-z0-9._\-]+", "Bearer [已脱敏]");
            result = Regex.Replace(result, @"sk-[A-Za-z0-9_\-]{8,}", "[已脱敏]");
            return result.Replace("\u001b[", "[");
        }

        public static string MaskKey(string value)
        {
            if (string.IsNullOrEmpty(value)) return "—";
            if (value.IndexOf("***", StringComparison.Ordinal) >= 0) return value;
            if (value.Length <= 10) return new string('•', Math.Max(6, value.Length));
            return value.Substring(0, 5) + "••••••" + value.Substring(value.Length - 4);
        }
    }

    internal static class Theme
    {
        public static readonly Brush Background = Brush("#123354");
        public static readonly Brush Sidebar = Brush("#102B49");
        public static readonly Brush Surface = Brush("#F21A436C");
        public static readonly Brush SurfaceAlt = Brush("#173A60");
        public static readonly Brush TitleBar = Brush("#1A4772");
        public static readonly Brush Primary = Brush("#6FA8DC");
        public static readonly Brush Highlight = Brush("#93CDF3");
        public static readonly Brush Hover = Brush("#2B5D89");
        public static readonly Brush Text = Brush("#F5FAFF");
        public static readonly Brush Muted = Brush("#BDD0E3");
        public static readonly Brush Gold = Brush("#D5AE6D");
        public static readonly Brush Danger = Brush("#FF7188");
        public static readonly Brush Success = Brush("#56D4B3");
        public static readonly Brush Warning = Brush("#F1B763");
        public static readonly Brush Border = Brush("#3A6D98");

        public static Brush Brush(string hex)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }
    }

    internal static class Ui
    {
        public static TextBlock Text(string value, double size, Brush color, FontWeight weight)
        {
            return new TextBlock { Text = value, FontSize = size, Foreground = color, FontWeight = weight, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        }

        public static Border Card(UIElement child)
        {
            return new Border
            {
                Background = Theme.Surface,
                BorderBrush = Theme.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20),
                Margin = new Thickness(0, 0, 0, 16),
                Child = child
            };
        }

        public static Button Button(string text, RoutedEventHandler click, bool primary)
        {
            var button = new Button
            {
                Content = text,
                Height = 36,
                MinWidth = 86,
                Margin = new Thickness(0, 0, 8, 0),
                Padding = new Thickness(14, 0, 14, 0),
                Background = primary ? Theme.Primary : Theme.SurfaceAlt,
                Foreground = Theme.Text,
                BorderBrush = primary ? Theme.Highlight : Theme.Border,
                BorderThickness = new Thickness(1),
                FontWeight = FontWeights.SemiBold,
                FontSize = 13.5,
                Cursor = Cursors.Hand,
                Focusable = false
            };
            button.Click += click;
            return button;
        }

        public static Button DangerButton(string text, RoutedEventHandler click)
        {
            var button = Button(text, click, false);
            button.Foreground = Theme.Danger;
            return button;
        }

        public static TextBox TextBox(string initial)
        {
            return new TextBox
            {
                Text = initial ?? string.Empty,
                Height = 36,
                Padding = new Thickness(10, 6, 10, 6),
                Background = Theme.SurfaceAlt,
                Foreground = Theme.Text,
                BorderBrush = Theme.Border,
                CaretBrush = Theme.Text,
                SelectionBrush = Theme.Primary,
                FontSize = 13.5,
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        public static PasswordBox PasswordBox()
        {
            return new PasswordBox
            {
                Height = 36,
                Padding = new Thickness(10, 6, 10, 6),
                Background = Theme.SurfaceAlt,
                Foreground = Theme.Text,
                BorderBrush = Theme.Border,
                CaretBrush = Theme.Text,
                FontSize = 13.5,
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        public static ComboBox ComboBox(params string[] values)
        {
            var combo = new ComboBox
            {
                Height = 36,
                MinWidth = 120,
                Padding = new Thickness(8, 3, 8, 3),
                Background = Theme.SurfaceAlt,
                Foreground = Theme.Text,
                BorderBrush = Theme.Border,
                FontSize = 13.5
            };
            foreach (var value in values) combo.Items.Add(value);
            if (combo.Items.Count > 0) combo.SelectedIndex = 0;
            return combo;
        }

        public static FrameworkElement Field(string label, Control control)
        {
            var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var title = Text(label, 13, Theme.Muted, FontWeights.SemiBold);
            title.Margin = new Thickness(0, 0, 0, 5);
            stack.Children.Add(title);
            stack.Children.Add(control);
            return stack;
        }

        public static StackPanel Actions(params UIElement[] controls)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var control in controls) panel.Children.Add(control);
            return panel;
        }

        public static Grid PageHeader(string title, UIElement actions)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 18) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(Text(title, 25, Theme.Text, FontWeights.Bold));
            if (actions != null)
            {
                Grid.SetColumn(actions, 1);
                grid.Children.Add(actions);
            }
            return grid;
        }

        public static DataGrid DataGrid()
        {
            var grid = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Single,
                SelectionUnit = DataGridSelectionUnit.FullRow,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                Background = Theme.SurfaceAlt,
                Foreground = Theme.Text,
                BorderBrush = Theme.Border,
                BorderThickness = new Thickness(1),
                RowBackground = Theme.Surface,
                AlternatingRowBackground = Theme.Brush("#214C76"),
                HorizontalGridLinesBrush = Theme.Border,
                VerticalGridLinesBrush = Theme.Border,
                RowHeight = 40,
                ColumnHeaderHeight = 40,
                FontSize = 13,
                MinHeight = 220,
                MaxHeight = 500,
                EnableRowVirtualization = true,
                EnableColumnVirtualization = true
            };

            var headerStyle = new Style(typeof(DataGridColumnHeader));
            headerStyle.Setters.Add(new Setter(Control.BackgroundProperty, Theme.TitleBar));
            headerStyle.Setters.Add(new Setter(Control.ForegroundProperty, Theme.Text));
            headerStyle.Setters.Add(new Setter(Control.BorderBrushProperty, Theme.Border));
            headerStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 1, 1)));
            headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 0, 12, 0)));
            headerStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            headerStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left));
            headerStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            grid.ColumnHeaderStyle = headerStyle;

            var rowStyle = new Style(typeof(DataGridRow));
            rowStyle.Setters.Add(new Setter(Control.ForegroundProperty, Theme.Text));
            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Hover));
            rowStyle.Triggers.Add(hoverTrigger);
            var selectedTrigger = new Trigger { Property = DataGridRow.IsSelectedProperty, Value = true };
            selectedTrigger.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Primary));
            selectedTrigger.Setters.Add(new Setter(Control.ForegroundProperty, Theme.Text));
            rowStyle.Triggers.Add(selectedTrigger);
            grid.RowStyle = rowStyle;

            var cellStyle = new Style(typeof(DataGridCell));
            cellStyle.Setters.Add(new Setter(Control.ForegroundProperty, Theme.Text));
            cellStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            cellStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            cellStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(11, 0, 11, 0)));
            cellStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            grid.CellStyle = cellStyle;
            return grid;
        }

        public static DataGridTextColumn Column(string title, string path, double width)
        {
            return new DataGridTextColumn { Header = title, Binding = new Binding(path), Width = width <= 0 ? new DataGridLength(1, DataGridLengthUnitType.Star) : new DataGridLength(width) };
        }

        public static Image ImageAsset(string fileName, double width, double height)
        {
            var image = new Image { Width = width, Height = height, Stretch = Stretch.Uniform, IsHitTestVisible = false };
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", fileName);
            if (!File.Exists(path)) return image;
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                image.Source = bitmap;
            }
            catch { }
            return image;
        }

        public static Image BackgroundAsset(string fileName, double opacity)
        {
            var image = ImageAsset(fileName, double.NaN, double.NaN);
            image.Stretch = Stretch.UniformToFill;
            image.HorizontalAlignment = HorizontalAlignment.Stretch;
            image.VerticalAlignment = VerticalAlignment.Stretch;
            image.Opacity = opacity;
            return image;
        }

        public static string DisplayDate(string value)
        {
            DateTime parsed;
            return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out parsed) ? parsed.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : (string.IsNullOrEmpty(value) ? "—" : value);
        }
    }
}
