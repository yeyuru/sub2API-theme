using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Sub2ApiDesktop
{
    internal sealed class LocalSettingsStore
    {
        private readonly string settingsPath;

        public LocalSettingsStore(string path = null)
        {
            settingsPath = string.IsNullOrWhiteSpace(path) ? AppPaths.SettingsPath : path;
        }

        public LocalSettings Load()
        {
            AppPaths.Ensure();
            try
            {
                if (!File.Exists(settingsPath)) return LocalSettings.Defaults();
                var data = Json.Deserialize(File.ReadAllText(settingsPath, Encoding.UTF8));
                var dict = Json.Object(data);
                if (dict == null) return LocalSettings.Defaults();
                var settings = LocalSettings.Defaults();
                settings.RememberedEmail = Json.String(dict, "remembered_email");
                settings.RememberEmail = ReadBool(dict, "remember_email", true);
                settings.RememberPassword = ReadBool(dict, "remember_password", false);
                settings.AutoLogin = ReadBool(dict, "auto_login", false);
                settings.AutoStartServices = ReadBool(dict, "auto_start_services", true);
                settings.AutoStartDocker = ReadBool(dict, "auto_start_docker", true);
                settings.StartMinimized = ReadBool(dict, "start_minimized", false);
                settings.LogLines = Clamp(Json.Int(dict, "log_lines"), 50, 2000, 200);
                settings.RefreshSeconds = Clamp(Json.Int(dict, "refresh_seconds"), 5, 120, 15);
                return settings;
            }
            catch { return LocalSettings.Defaults(); }
        }

        public void Save(LocalSettings settings)
        {
            AppPaths.Ensure();
            var directory = Path.GetDirectoryName(settingsPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var payload = new Dictionary<string, object>
            {
                { "remembered_email", settings.RememberedEmail ?? string.Empty },
                { "remember_email", settings.RememberEmail },
                { "remember_password", settings.RememberPassword },
                { "auto_login", settings.AutoLogin },
                { "auto_start_services", settings.AutoStartServices },
                { "auto_start_docker", settings.AutoStartDocker },
                { "start_minimized", settings.StartMinimized },
                { "log_lines", settings.LogLines },
                { "refresh_seconds", settings.RefreshSeconds },
                { "api_base_url", AppPaths.ApiBase },
                { "run_mode", "standard" }
            };
            File.WriteAllText(settingsPath, Json.Serialize(payload), Encoding.UTF8);
        }

        private static bool ReadBool(IDictionary<string, object> dict, string key, bool fallback)
        {
            object value;
            if (!dict.TryGetValue(key, out value)) return fallback;
            bool parsed;
            return bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out parsed) ? parsed : fallback;
        }

        private static int Clamp(int value, int min, int max, int fallback)
        {
            if (value == 0) return fallback;
            return Math.Max(min, Math.Min(max, value));
        }
    }

    internal sealed class CredentialVault
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Sub2API.Desktop.Credentials.v1");
        private readonly string credentialsPath;

        public CredentialVault(string path = null)
        {
            credentialsPath = string.IsNullOrWhiteSpace(path) ? AppPaths.CredentialsPath : path;
        }


        public void Save(CredentialRecord record)
        {
            AppPaths.Ensure();
            var directory = Path.GetDirectoryName(credentialsPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var payload = new Dictionary<string, object>
            {
                { "version", 1 },
                { "email", record == null ? string.Empty : record.Email ?? string.Empty },
                { "password", record == null ? string.Empty : record.Password ?? string.Empty },
                { "refresh_token", record == null ? string.Empty : record.RefreshToken ?? string.Empty }
            };
            var clear = Encoding.UTF8.GetBytes(Json.Serialize(payload));
            var encrypted = ProtectedData.Protect(clear, Entropy, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(credentialsPath, encrypted);
        }

        public CredentialRecord Load()
        {
            try
            {
                if (!File.Exists(credentialsPath)) return new CredentialRecord();
                var encrypted = File.ReadAllBytes(credentialsPath);
                var clear = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
                var dict = Json.Object(Json.Deserialize(Encoding.UTF8.GetString(clear)));
                if (dict == null) return new CredentialRecord();
                return new CredentialRecord
                {
                    Email = Json.String(dict, "email"),
                    Password = Json.String(dict, "password"),
                    RefreshToken = Json.String(dict, "refresh_token")
                };
            }
            catch { return new CredentialRecord(); }
        }

        public void Clear()
        {
            try { if (File.Exists(credentialsPath)) File.Delete(credentialsPath); }
            catch { }
        }
    }

    internal sealed class TransportResult
    {
        public int StatusCode;
        public string Text;
        public byte[] Bytes;
        public string ContentType;
    }

    internal sealed class ApiClient
    {
        private readonly Func<ApiSession> sessionProvider;
        private readonly Action<ApiSession> sessionChanged;
        private readonly Action sessionExpired;
        private readonly SemaphoreSlim refreshLock = new SemaphoreSlim(1, 1);

        public ApiClient(Func<ApiSession> sessionProvider, Action<ApiSession> sessionChanged, Action sessionExpired)
        {
            this.sessionProvider = sessionProvider;
            this.sessionChanged = sessionChanged;
            this.sessionExpired = sessionExpired;
        }

        public Task<object> GetAsync(string path, bool admin, bool user)
        {
            return SendAsync("GET", path, null, admin, user, true);
        }

        public Task<object> PostAsync(string path, object body, bool admin, bool user)
        {
            return SendAsync("POST", path, body, admin, user, true);
        }

        public Task<object> PutAsync(string path, object body, bool admin, bool user)
        {
            return SendAsync("PUT", path, body, admin, user, true);
        }

        public Task<object> DeleteAsync(string path, bool admin, bool user)
        {
            return SendAsync("DELETE", path, null, admin, user, true);
        }

        public async Task<ApiSession> LoginAsync(string email, string password)
        {
            var body = new Dictionary<string, object> { { "email", email }, { "password", password } };
            var data = await SendAsync("POST", "/api/v1/auth/login", body, false, false, false);
            var dict = Json.Object(data);
            if (dict == null) throw new ApiCallException(0, "INVALID_RESPONSE", "登录响应格式无效。");
            if (Json.Bool(dict, "requires_2fa"))
            {
                throw new TwoFactorRequiredException(Json.String(dict, "temp_token"));
            }
            return ParseSession(dict, email);
        }

        public async Task<ApiSession> Login2FaAsync(string tempToken, string code, string email)
        {
            var body = new Dictionary<string, object> { { "temp_token", tempToken }, { "totp_code", code } };
            var data = await SendAsync("POST", "/api/v1/auth/login/2fa", body, false, false, false);
            var dict = Json.Object(data);
            if (dict == null) throw new ApiCallException(0, "INVALID_RESPONSE", "二次验证响应格式无效。");
            return ParseSession(dict, email);
        }

        public async Task<ApiSession> RestoreAsync(string email, string refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken)) return null;
            var seed = new ApiSession { Email = email, RefreshToken = refreshToken };
            var refreshed = await RefreshSessionAsync(seed);
            if (refreshed == null) return null;
            var current = await SendAsyncWithSession("GET", "/api/v1/auth/me", null, false, true, refreshed);
            var user = Json.Object(current);
            if (user != null) ApplyUser(refreshed, user, email);
            sessionChanged(refreshed);
            return refreshed;
        }

        public async Task LogoutAsync(ApiSession session)
        {
            if (session == null || string.IsNullOrEmpty(session.RefreshToken)) return;
            try
            {
                await SendAsyncWithSession("POST", "/api/v1/auth/logout", new Dictionary<string, object> { { "refresh_token", session.RefreshToken } }, false, false, session);
            }
            catch { }
        }

        public async Task<byte[]> DownloadAsync(string path, object body, bool admin)
        {
            var session = sessionProvider();
            var result = await RequestAsync("POST", path, body, admin, false, session, false, true);
            return result.Bytes ?? Encoding.UTF8.GetBytes(result.Text ?? string.Empty);
        }

        private async Task<object> SendAsync(string method, string path, object body, bool admin, bool user, bool retry)
        {
            var session = sessionProvider();
            ApiCallException failure = null;
            try
            {
                return await SendAsyncWithSession(method, path, body, admin, user, session);
            }
            catch (ApiCallException exception)
            {
                failure = exception;
            }
            if (!retry || failure.StatusCode != 401 || session == null || string.IsNullOrEmpty(session.RefreshToken) || path.IndexOf("/auth/", StringComparison.OrdinalIgnoreCase) >= 0) throw failure;
                var refreshed = await RefreshSharedAsync(session);
                if (refreshed == null)
                {
                    sessionExpired();
                    throw new ApiCallException(401, "TOKEN_REFRESH_FAILED", "登录已过期，请重新登录。");
                }
                return await SendAsyncWithSession(method, path, body, admin, user, refreshed);
        }

        private async Task<object> SendAsyncWithSession(string method, string path, object body, bool admin, bool user, ApiSession session)
        {
            var result = await RequestAsync(method, path, body, admin, user, session, false, false);
            try { return Json.Unwrap(result.Text); }
            catch (ApiCallException exception)
            {
                throw new ApiCallException(result.StatusCode, exception.ErrorCode, string.IsNullOrEmpty(exception.Message) ? "请求失败。" : exception.Message);
            }
        }

        private async Task<ApiSession> RefreshSharedAsync(ApiSession oldSession)
        {
            await refreshLock.WaitAsync();
            try
            {
                var latest = sessionProvider();
                if (latest != null && latest != oldSession && !string.IsNullOrEmpty(latest.AccessToken)) return latest;
                var refreshed = await RefreshSessionAsync(oldSession);
                if (refreshed != null) sessionChanged(refreshed);
                return refreshed;
            }
            catch { return null; }
            finally { refreshLock.Release(); }
        }

        private async Task<ApiSession> RefreshSessionAsync(ApiSession oldSession)
        {
            var body = new Dictionary<string, object> { { "refresh_token", oldSession.RefreshToken } };
            var result = await RequestAsync("POST", "/api/v1/auth/refresh", body, false, false, null, false, false);
            var data = Json.Object(Json.Unwrap(result.Text));
            if (data == null || string.IsNullOrEmpty(Json.String(data, "access_token"))) return null;
            return new ApiSession
            {
                AccessToken = Json.String(data, "access_token"),
                RefreshToken = string.IsNullOrEmpty(Json.String(data, "refresh_token")) ? oldSession.RefreshToken : Json.String(data, "refresh_token"),
                Email = oldSession.Email,
                DisplayName = oldSession.DisplayName,
                IsAdmin = oldSession.IsAdmin,
                LoginAt = oldSession.LoginAt == default(DateTime) ? DateTime.Now : oldSession.LoginAt
            };
        }

        private static ApiSession ParseSession(IDictionary<string, object> data, string fallbackEmail)
        {
            var accessToken = Json.String(data, "access_token");
            if (string.IsNullOrEmpty(accessToken)) throw new ApiCallException(0, "MISSING_TOKEN", "登录响应中没有访问令牌。");
            var session = new ApiSession
            {
                AccessToken = accessToken,
                RefreshToken = Json.String(data, "refresh_token"),
                Email = fallbackEmail,
                LoginAt = DateTime.Now
            };
            var user = Json.Dict(data, "user");
            if (user != null) ApplyUser(session, user, fallbackEmail);
            return session;
        }

        private static void ApplyUser(ApiSession session, IDictionary<string, object> user, string fallbackEmail)
        {
            session.Email = Json.String(user, "email");
            if (string.IsNullOrEmpty(session.Email)) session.Email = fallbackEmail;
            session.DisplayName = Json.String(user, "username", "name", "display_name");
            var role = Json.String(user, "role");
            session.IsAdmin = Json.Bool(user, "is_admin") || string.Equals(role, "admin", StringComparison.OrdinalIgnoreCase);
        }

        private async Task<TransportResult> RequestAsync(string method, string path, object body, bool admin, bool user, ApiSession session, bool ignoreJson, bool binary)
        {
            return await Task.Run(delegate
            {
                var request = (HttpWebRequest)WebRequest.Create(AppPaths.ApiBase + path);
                request.Method = method;
                request.Accept = binary ? "application/zip, application/octet-stream" : "application/json";
                request.ContentType = "application/json";
                request.Timeout = 30000;
                request.ReadWriteTimeout = 30000;
                request.Headers[HttpRequestHeader.AcceptLanguage] = "zh-CN";
                request.Headers["X-Client-Timezone"] = TimeZoneInfo.Local.Id;
                if (admin) request.Headers["X-Admin-UI-Request"] = "1";
                if (user) request.Headers["X-User-UI-Request"] = "1";
                if (session != null && !string.IsNullOrEmpty(session.AccessToken)) request.Headers[HttpRequestHeader.Authorization] = "Bearer " + session.AccessToken;
                if (body != null)
                {
                    var bytes = Encoding.UTF8.GetBytes(Json.Serialize(body));
                    request.ContentLength = bytes.Length;
                    using (var stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
                }
                try
                {
                    using (var response = (HttpWebResponse)request.GetResponse()) return ReadResponse(response, binary);
                }
                catch (WebException exception)
                {
                    var response = exception.Response as HttpWebResponse;
                    if (response == null) throw new ApiCallException(0, "NETWORK_ERROR", "无法连接本地服务：" + exception.Message);
                    using (response)
                    {
                        var result = ReadResponse(response, false);
                        var message = ExtractError(result.Text, response.StatusDescription);
                        throw new ApiCallException((int)response.StatusCode, ExtractErrorCode(result.Text), message);
                    }
                }
            });
        }

        private static TransportResult ReadResponse(HttpWebResponse response, bool binary)
        {
            using (var stream = response.GetResponseStream())
            using (var memory = new MemoryStream())
            {
                if (stream != null) stream.CopyTo(memory);
                var bytes = memory.ToArray();
                return new TransportResult
                {
                    StatusCode = (int)response.StatusCode,
                    Bytes = binary ? bytes : null,
                    Text = binary ? string.Empty : Encoding.UTF8.GetString(bytes),
                    ContentType = response.ContentType
                };
            }
        }

        private static string ExtractError(string payload, string fallback)
        {
            try
            {
                var root = Json.Object(Json.Deserialize(payload));
                var message = Json.String(root, "message", "error", "detail");
                var data = Json.Dict(root, "data");
                if (string.IsNullOrEmpty(message)) message = Json.String(data, "message", "error");
                return string.IsNullOrEmpty(message) ? fallback : message;
            }
            catch { return string.IsNullOrEmpty(fallback) ? "请求失败。" : fallback; }
        }

        private static string ExtractErrorCode(string payload)
        {
            try { return Json.String(Json.Object(Json.Deserialize(payload)), "code"); }
            catch { return string.Empty; }
        }
    }

    internal sealed class TwoFactorRequiredException : Exception
    {
        public string TempToken { get; private set; }
        public TwoFactorRequiredException(string tempToken) : base("请输入 TOTP 验证码。") { TempToken = tempToken; }
    }

    internal sealed class ProcessResult
    {
        public int ExitCode;
        public string Output;
        public string Error;
    }

    internal sealed class DockerService
    {
        private readonly string projectRoot;
        private readonly Func<LocalSettings> settings;

        public DockerService(string projectRoot, Func<LocalSettings> settings)
        {
            this.projectRoot = projectRoot;
            this.settings = settings;
        }

        public string ProjectRoot { get { return projectRoot; } }

        public async Task EnsureReadyAsync()
        {
            var probe = await RunAsync("info --format \"{{.ServerVersion}}\"", 15000);
            if (probe.ExitCode == 0) return;
            if (!settings().AutoStartDocker) throw new InvalidOperationException("Docker Desktop 未运行，自动启动已关闭。");
            var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Docker", "Docker", "Docker Desktop.exe");
            if (!File.Exists(executable)) throw new InvalidOperationException("未找到 Docker Desktop：" + executable);
            Process.Start(new ProcessStartInfo { FileName = executable, UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden });
            for (var i = 0; i < 90; i++)
            {
                await Task.Delay(2000);
                probe = await RunAsync("info --format \"{{.ServerVersion}}\"", 15000);
                if (probe.ExitCode == 0) return;
            }
            throw new TimeoutException("等待 Docker Desktop 就绪超时。");
        }

        public async Task StartAsync()
        {
            ValidateRoot();
            await EnsureReadyAsync();
            var result = await RunAsync(Compose("up -d --build"), 240000);
            if (result.ExitCode != 0) throw new InvalidOperationException("Docker Compose 启动失败：" + SecretFilter.Clean(result.Error));
        }

        public async Task StopAsync()
        {
            ValidateRoot();
            var result = await RunAsync(Compose("stop"), 90000);
            if (result.ExitCode != 0) throw new InvalidOperationException("Docker Compose 停止失败：" + SecretFilter.Clean(result.Error));
        }

        public async Task RestartAsync()
        {
            ValidateRoot();
            await EnsureReadyAsync();
            var result = await RunAsync(Compose("restart"), 180000);
            if (result.ExitCode != 0) throw new InvalidOperationException("Docker Compose 重启失败：" + SecretFilter.Clean(result.Error));
        }

        public async Task<IList<ContainerRow>> ContainersAsync()
        {
            var result = await RunAsync("ps --filter name=sub2api --format \"{{.Names}}|{{.State}}|{{.Status}}|{{.Ports}}\"", 15000);
            var rows = new List<ContainerRow>();
            if (result.ExitCode != 0) return rows;
            foreach (var line in result.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = line.Split(new[] { '|' }, 4);
                rows.Add(new ContainerRow
                {
                    Name = parts.Length > 0 ? parts[0] : string.Empty,
                    State = parts.Length > 1 ? parts[1] : string.Empty,
                    Status = parts.Length > 2 ? parts[2] : string.Empty,
                    Ports = parts.Length > 3 ? parts[3] : string.Empty
                });
            }
            return rows;
        }

        public async Task<bool> IsHealthyAsync()
        {
            return await Task.Run(delegate
            {
                try
                {
                    var request = (HttpWebRequest)WebRequest.Create(AppPaths.HealthUrl);
                    request.Timeout = 3500;
                    using (var response = (HttpWebResponse)request.GetResponse()) return (int)response.StatusCode >= 200 && (int)response.StatusCode < 300;
                }
                catch { return false; }
            });
        }

        public async Task<bool> WaitHealthyAsync()
        {
            for (var i = 0; i < 60; i++)
            {
                if (await IsHealthyAsync()) return true;
                await Task.Delay(1000);
            }
            return false;
        }

        public async Task<string> LogsAsync(string service, int lines)
        {
            var selected = string.IsNullOrWhiteSpace(service) || service == "全部" ? string.Empty : " " + service;
            var result = await RunAsync(Compose("logs --tail=" + Math.Max(50, Math.Min(2000, lines)) + selected), 30000);
            return SecretFilter.Clean(result.ExitCode == 0 ? result.Output : result.Error);
        }

        public async Task<string> CreateDiagnosticAsync()
        {
            AppPaths.Ensure();
            var directory = Path.Combine(AppPaths.RuntimeRoot, "diagnostics", "diagnostic-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(directory);
            var docker = await RunAsync("version", 20000);
            var compose = await RunAsync(Compose("config --no-interpolate"), 30000);
            var containers = await RunAsync("ps --filter name=sub2api --format \"{{.Names}}|{{.Status}}|{{.Ports}}\"", 15000);
            File.WriteAllText(Path.Combine(directory, "docker.txt"), SecretFilter.Clean(docker.Output + Environment.NewLine + docker.Error), Encoding.UTF8);
            File.WriteAllText(Path.Combine(directory, "compose.txt"), SecretFilter.Clean(compose.Output + Environment.NewLine + compose.Error), Encoding.UTF8);
            File.WriteAllText(Path.Combine(directory, "containers.txt"), SecretFilter.Clean(containers.Output + Environment.NewLine + containers.Error), Encoding.UTF8);
            File.WriteAllText(Path.Combine(directory, "summary.txt"), "API=" + AppPaths.ApiBase + Environment.NewLine + "RUN_MODE=standard" + Environment.NewLine + "HEALTH=" + await IsHealthyAsync(), Encoding.UTF8);
            return directory;
        }

        private void ValidateRoot()
        {
            if (string.IsNullOrEmpty(projectRoot) || !Directory.Exists(projectRoot)) throw new InvalidOperationException("未找到 Sub2API 项目目录。");
        }

        private string Compose(string tail)
        {
            return "compose --env-file " + Quote("deploy/.env") + " -f " + Quote("deploy/docker-compose.local.yml") + " -f " + Quote("deploy/docker-compose.unified.yml") + " " + tail;
        }

        public Task<ProcessResult> RunAsync(string arguments, int timeout)
        {
            return Task.Run(delegate
            {
                var info = new ProcessStartInfo
                {
                    FileName = "docker.exe",
                    Arguments = arguments,
                    WorkingDirectory = string.IsNullOrEmpty(projectRoot) ? AppDomain.CurrentDomain.BaseDirectory : projectRoot,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                info.EnvironmentVariables["RUN_MODE"] = "standard";
                using (var process = new Process { StartInfo = info })
                {
                    try { process.Start(); }
                    catch (Exception exception) { return new ProcessResult { ExitCode = -1, Error = exception.Message, Output = string.Empty }; }
                    var output = process.StandardOutput.ReadToEndAsync();
                    var error = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(timeout))
                    {
                        try { process.Kill(); } catch { }
                        return new ProcessResult { ExitCode = -2, Error = "命令执行超时。", Output = string.Empty };
                    }
                    Task.WaitAll(output, error);
                    return new ProcessResult { ExitCode = process.ExitCode, Output = output.Result, Error = error.Result };
                }
            });
        }

        private static string Quote(string value) { return "\"" + value.Replace("\"", "\\\"") + "\""; }
    }
}
