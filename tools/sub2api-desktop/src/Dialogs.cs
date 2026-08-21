using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace Sub2ApiDesktop
{
    internal abstract class FormDialogBase : Window
    {
        protected readonly StackPanel Form = new StackPanel();
        protected bool Accepted;

        protected FormDialogBase(string title, double width, double height)
        {
            Title = title;
            Width = width;
            Height = height;
            MinWidth = Math.Min(width, 520);
            MinHeight = Math.Min(height, 540);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Theme.Background;
            Foreground = Theme.Text;
            FontFamily = new System.Windows.Media.FontFamily("Microsoft YaHei UI");
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(22), Content = Form };
            Content = scroll;
        }

        protected void AddActions(RoutedEventHandler save)
        {
            Form.Children.Add(Ui.Actions(
                Ui.Button("保存", save, true),
                Ui.Button("取消", delegate { DialogResult = false; Close(); }, false)));
        }

        protected static int IntValue(TextBox box, int fallback)
        {
            int value;
            return int.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        protected static decimal DecimalValue(TextBox box, decimal fallback)
        {
            decimal value;
            return decimal.TryParse(box.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        protected static object[] Lines(string text)
        {
            var list = new List<object>();
            foreach (var part in (text ?? string.Empty).Split(new[] { '\r', '\n', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var value = part.Trim();
                if (value.Length > 0) list.Add(value);
            }
            return list.ToArray();
        }
    }

    internal sealed class ApiKeyDialog : FormDialogBase
    {
        private readonly TextBox name;
        private readonly TextBox groupId;
        private readonly TextBox customKey;
        private readonly TextBox quota;
        private readonly TextBox expiry;
        private readonly TextBox whitelist;
        private readonly TextBox blacklist;
        private readonly TextBox rate5h;
        private readonly TextBox rate1d;
        private readonly TextBox rate7d;
        private readonly bool editing;
        public IDictionary<string, object> Payload { get; private set; }

        public ApiKeyDialog(ApiKeyRow source) : base(source == null ? "创建 API Key" : "编辑 API Key", 620, 760)
        {
            editing = source != null;
            name = Ui.TextBox(source == null ? string.Empty : source.Name);
            groupId = Ui.TextBox(string.Empty);
            customKey = Ui.TextBox(string.Empty);
            quota = Ui.TextBox(source == null ? "0" : source.Quota.ToString(CultureInfo.InvariantCulture));
            expiry = Ui.TextBox(string.Empty);
            whitelist = Ui.TextBox(source == null ? string.Empty : source.IpWhitelist);
            blacklist = Ui.TextBox(source == null ? string.Empty : source.IpBlacklist);
            rate5h = Ui.TextBox(source == null ? "0" : source.Rate5h.ToString(CultureInfo.InvariantCulture));
            rate1d = Ui.TextBox(source == null ? "0" : source.Rate1d.ToString(CultureInfo.InvariantCulture));
            rate7d = Ui.TextBox(source == null ? "0" : source.Rate7d.ToString(CultureInfo.InvariantCulture));
            Form.Children.Add(Ui.Field("名称", name));
            Form.Children.Add(Ui.Field("分组 ID（留空使用默认分组）", groupId));
            if (!editing) Form.Children.Add(Ui.Field("自定义 Key（可选）", customKey));
            Form.Children.Add(Ui.Field("额度 USD（0 表示不限）", quota));
            if (!editing) Form.Children.Add(Ui.Field("有效天数（0 表示永久）", expiry));
            Form.Children.Add(Ui.Field("IP 白名单（逗号或换行分隔）", whitelist));
            Form.Children.Add(Ui.Field("IP 黑名单（逗号或换行分隔）", blacklist));
            Form.Children.Add(Ui.Field("5 小时限额", rate5h));
            Form.Children.Add(Ui.Field("1 天限额", rate1d));
            Form.Children.Add(Ui.Field("7 天限额", rate7d));
            AddActions(delegate { Save(); });
        }

        private void Save()
        {
            if (string.IsNullOrWhiteSpace(name.Text))
            {
                MessageBox.Show(this, "请输入名称。", "校验失败", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var payload = new Dictionary<string, object>();
            payload["name"] = name.Text.Trim();
            int parsedGroup;
            if (int.TryParse(groupId.Text.Trim(), out parsedGroup) && parsedGroup > 0) payload["group_id"] = parsedGroup;
            if (!editing && !string.IsNullOrWhiteSpace(customKey.Text)) payload["custom_key"] = customKey.Text.Trim();
            payload["quota"] = DecimalValue(quota, 0);
            if (!editing)
            {
                var days = IntValue(expiry, 0);
                if (days > 0) payload["expires_in_days"] = days;
            }
            payload["ip_whitelist"] = Lines(whitelist.Text);
            payload["ip_blacklist"] = Lines(blacklist.Text);
            payload["rate_limit_5h"] = IntValue(rate5h, 0);
            payload["rate_limit_1d"] = IntValue(rate1d, 0);
            payload["rate_limit_7d"] = IntValue(rate7d, 0);
            Payload = payload;
            Accepted = true;
            DialogResult = true;
            Close();
        }
    }

    internal sealed class UpstreamDialog : FormDialogBase
    {
        private readonly TextBox name;
        private readonly ComboBox platform;
        private readonly TextBox baseUrl;
        private readonly PasswordBox apiKey;
        private readonly TextBox price;
        private readonly TextBox priority;
        private readonly TextBox weight;
        private readonly TextBox lunaModels;
        private readonly bool editing;
        public IDictionary<string, object> Payload { get; private set; }

        public UpstreamDialog(UpstreamRow source) : base(source == null ? "添加上游" : "编辑上游", 640, 720)
        {
            editing = source != null;
            name = Ui.TextBox(source == null ? string.Empty : source.Name);
            platform = Ui.ComboBox("openai", "anthropic", "gemini", "grok");
            if (source != null)
            {
                for (var i = 0; i < platform.Items.Count; i++) if (string.Equals(Convert.ToString(platform.Items[i]), source.Platform, StringComparison.OrdinalIgnoreCase)) platform.SelectedIndex = i;
            }
            baseUrl = Ui.TextBox(source == null ? string.Empty : source.BaseUrl);
            apiKey = Ui.PasswordBox();
            price = Ui.TextBox(source == null ? "1" : source.Price.ToString(CultureInfo.InvariantCulture));
            priority = Ui.TextBox(source == null ? "0" : source.Priority.ToString(CultureInfo.InvariantCulture));
            weight = Ui.TextBox(source == null ? "1" : source.Weight.ToString(CultureInfo.InvariantCulture));
            lunaModels = Ui.TextBox(source == null || source.Luna != "支持" ? string.Empty : "luna");
            Form.Children.Add(Ui.Field("名称", name));
            Form.Children.Add(Ui.Field("协议平台", platform));
            Form.Children.Add(Ui.Field("Base URL", baseUrl));
            Form.Children.Add(Ui.Field(editing ? "API Key（留空表示不修改）" : "API Key", apiKey));
            Form.Children.Add(Ui.Field("价格倍率（越小越优先）", price));
            Form.Children.Add(Ui.Field("优先级（越小越高）", priority));
            Form.Children.Add(Ui.Field("同价同优先级权重", weight));
            Form.Children.Add(Ui.Field("Luna 模型（逗号或换行分隔，留空表示不支持）", lunaModels));
            AddActions(delegate { Save(); });
        }

        private void Save()
        {
            if (string.IsNullOrWhiteSpace(name.Text) || string.IsNullOrWhiteSpace(baseUrl.Text))
            {
                MessageBox.Show(this, "名称和 Base URL 不能为空。", "校验失败", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var payload = new Dictionary<string, object>();
            payload["name"] = name.Text.Trim();
            payload["platform"] = Convert.ToString(platform.SelectedItem);
            payload["type"] = "upstream";
            payload["priority"] = IntValue(priority, 0);
            payload["rate_multiplier"] = DecimalValue(price, 1);
            payload["status"] = "active";
            var extra = new Dictionary<string, object>();
            extra["routing_weight"] = DecimalValue(weight, 1);
            extra["luna_models"] = Lines(lunaModels.Text);
            extra["rate_source"] = "manual";
            payload["extra"] = extra;
            if (!editing || !string.IsNullOrWhiteSpace(apiKey.Password))
            {
                var credentials = new Dictionary<string, object>();
                credentials["base_url"] = baseUrl.Text.Trim().TrimEnd('/');
                credentials["api_key"] = apiKey.Password;
                payload["credentials"] = credentials;
            }
            Payload = payload;
            DialogResult = true;
            Close();
        }
    }

    internal sealed class UserDialog : FormDialogBase
    {
        private readonly TextBox email;
        private readonly TextBox username;
        private readonly PasswordBox password;
        private readonly ComboBox role;
        private readonly ComboBox status;
        private readonly TextBox balance;
        private readonly TextBox concurrency;
        private readonly bool editing;
        public IDictionary<string, object> Payload { get; private set; }

        public UserDialog(AdminUserRow source) : base(source == null ? "创建用户" : "编辑用户", 600, 660)
        {
            editing = source != null;
            email = Ui.TextBox(source == null ? string.Empty : source.Email);
            username = Ui.TextBox(source == null ? string.Empty : source.Username);
            password = Ui.PasswordBox();
            role = Ui.ComboBox("user", "admin");
            status = Ui.ComboBox("active", "disabled");
            balance = Ui.TextBox(source == null ? "0" : source.Balance.ToString(CultureInfo.InvariantCulture));
            concurrency = Ui.TextBox(source == null ? "0" : source.Concurrency.ToString(CultureInfo.InvariantCulture));
            if (source != null)
            {
                role.SelectedIndex = string.Equals(source.Role, "admin", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                status.SelectedIndex = string.Equals(source.Status, "disabled", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            }
            Form.Children.Add(Ui.Field("邮箱", email));
            Form.Children.Add(Ui.Field("用户名", username));
            Form.Children.Add(Ui.Field(editing ? "新密码（留空不修改）" : "密码", password));
            Form.Children.Add(Ui.Field("角色", role));
            Form.Children.Add(Ui.Field("状态", status));
            Form.Children.Add(Ui.Field("余额", balance));
            Form.Children.Add(Ui.Field("并发数", concurrency));
            AddActions(delegate { Save(); });
        }

        private void Save()
        {
            if (string.IsNullOrWhiteSpace(email.Text) || (!editing && string.IsNullOrWhiteSpace(password.Password)))
            {
                MessageBox.Show(this, "邮箱和密码不能为空。", "校验失败", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var payload = new Dictionary<string, object>();
            payload["email"] = email.Text.Trim();
            payload["username"] = username.Text.Trim();
            if (!string.IsNullOrEmpty(password.Password)) payload["password"] = password.Password;
            payload["role"] = Convert.ToString(role.SelectedItem);
            payload["status"] = Convert.ToString(status.SelectedItem);
            payload["balance"] = DecimalValue(balance, 0);
            payload["concurrency"] = IntValue(concurrency, 0);
            Payload = payload;
            DialogResult = true;
            Close();
        }
    }

    internal sealed class TextPreviewDialog : Window
    {
        public TextPreviewDialog(string title, string text)
        {
            Title = title;
            Width = 820;
            Height = 620;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Theme.Background;
            var box = new TextBox
            {
                Text = SecretFilter.Clean(text ?? string.Empty),
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(18),
                Padding = new Thickness(12),
                Background = Theme.SurfaceAlt,
                Foreground = Theme.Text,
                BorderBrush = Theme.Border
            };
            Content = box;
        }
    }
}
