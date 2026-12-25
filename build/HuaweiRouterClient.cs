using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

namespace NetWatch
{
    /// <summary>
    /// Read-only client for the Huawei HG8145V5 / GI2907V5 web panel.
    /// Credentials are held only in memory for the lifetime of this client.
    /// No router configuration or filtering endpoints are implemented.
    /// </summary>
    public sealed class HuaweiRouterClient : IDisposable
    {
        private static readonly Regex LoginTokenPattern = new Regex(
            @"GetRandCnt\s*\(\)\s*\{\s*return\s+'([0-9a-f]{32})'",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex SessionIdPattern = new Regex(
            @"sid=([0-9a-f]{64})",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex DevicePattern = new Regex(
            @"new\s+USERDevice\s*\(([^)]*)\)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex HexEscapePattern = new Regex(
            @"\\x([0-9a-f]{2})", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex MacPattern = new Regex(
            @"^(?:[0-9a-f]{2}[:-]){5}[0-9a-f]{2}$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly string _host;
        private readonly string _username;
        private readonly string _password;
        private readonly Uri _baseUri;
        private readonly HttpClient _http;
        private string _sid;
        private bool _disposed;
        private readonly object _sync = new object();

        public HuaweiRouterClient(string host, string username, string password, bool useHttps)
        {
            IPAddress address;
            if (!IPAddress.TryParse((host ?? String.Empty).Trim(), out address) ||
                address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                !IsPrivateIPv4(address))
                throw new ArgumentException("Enter your router's private IPv4 gateway address (for example, 192.168.100.1).", "host");
            if (String.IsNullOrWhiteSpace(username))
                throw new ArgumentException("Enter the router web-panel username.", "username");
            if (String.IsNullOrEmpty(password))
                throw new ArgumentException("Enter the router web-panel password.", "password");

            _host = address.ToString();
            _username = username.Trim();
            _password = password;
            _baseUri = new Uri((useHttps ? "https" : "http") + "://" + _host + "/");

            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false
            };
            _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(12) };
        }

        public string RouterAddress { get { return _host; } }

        public IList<HuaweiRouterDevice> GetDevices()
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                if (String.IsNullOrEmpty(_sid))
                    LoginCore();

                string body = SendWithSession(HttpMethod.Post,
                    "/html/bbsp/common/GetLanUserDevInfo.asp");
                if (LoginTokenPattern.IsMatch(body))
                {
                    _sid = null;
                    LoginCore();
                    body = SendWithSession(HttpMethod.Post,
                        "/html/bbsp/common/GetLanUserDevInfo.asp");
                }
                if (LoginTokenPattern.IsMatch(body))
                    throw new InvalidOperationException("The router returned its login page instead of the device list. Check the account and firmware access permissions.");

                if (body.IndexOf("USERDevice", StringComparison.OrdinalIgnoreCase) < 0)
                    throw new InvalidOperationException("The router responded, but its device-list page did not contain the expected USERDevice data. This firmware may use a different page format.");

                return ParseDevices(body);
            }
        }

        private void LoginCore()
        {
            string loginPage = SendRaw(HttpMethod.Get, "/login.asp", null, null);
            string token = ParseLoginToken(loginPage);
            if (String.IsNullOrEmpty(token))
                throw new InvalidOperationException("Could not find the Huawei login token on /login.asp. The router firmware may use a different login page.");

            string encodedPassword = Convert.ToBase64String(Encoding.UTF8.GetBytes(_password));
            var fields = new Dictionary<string, string>
            {
                { "UserName", _username },
                { "PassWord", encodedPassword },
                { "x.X_HW_Token", token }
            };
            IEnumerable<string> setCookies;
            int loginStatus;
            using (var content = new FormUrlEncodedContent(fields))
            using (var response = Send(HttpMethod.Post, "/login.cgi", content, null))
            {
                response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                setCookies = response.Headers.Contains("Set-Cookie")
                    ? response.Headers.GetValues("Set-Cookie").ToArray()
                    : new string[0];
                loginStatus = (int)response.StatusCode;
            }

            string sid = ParseSessionId(String.Join(";", setCookies));
            if (String.IsNullOrEmpty(sid))
                throw new InvalidOperationException("Huawei did not return a session cookie (HTTP " + loginStatus + "). The username/password may be incorrect, or this firmware may require a different login method.");
            _sid = sid;
        }

        private string SendWithSession(HttpMethod method, string path)
        {
            string cookie = "Cookie=sid=" + _sid + ":Login:id=1";
            using (var response = Send(method, path, null, cookie))
            {
                string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                    return SendRaw(HttpMethod.Get, "/login.asp", null, null);
                EnsureSuccess(response, "Router device-list request");
                return body;
            }
        }

        private string SendRaw(HttpMethod method, string path, HttpContent content, string cookie)
        {
            using (var response = Send(method, path, content, cookie))
            {
                EnsureSuccess(response, "Router login-page request");
                return response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            }
        }

        private HttpResponseMessage Send(HttpMethod method, string path, HttpContent content, string cookie)
        {
            using (var request = new HttpRequestMessage(method, new Uri(_baseUri, path)))
            {
                if (content != null) request.Content = content;
                if (!String.IsNullOrEmpty(cookie))
                    request.Headers.TryAddWithoutValidation("Cookie", cookie);
                request.Headers.TryAddWithoutValidation("User-Agent", "NetWatch/0.5.5");
                return _http.SendAsync(request).GetAwaiter().GetResult();
            }
        }

        private static void EnsureSuccess(HttpResponseMessage response, string operation)
        {
            if (response == null) throw new InvalidOperationException(operation + " failed: no HTTP response.");
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(operation + " failed with HTTP " + (int)response.StatusCode + " (" + response.ReasonPhrase + ").");
        }

        internal static string ParseLoginToken(string body)
        {
            if (String.IsNullOrEmpty(body)) return null;
            Match match = LoginTokenPattern.Match(body);
            return match.Success ? match.Groups[1].Value : null;
        }

        internal static string ParseSessionId(string setCookieHeader)
        {
            if (String.IsNullOrEmpty(setCookieHeader)) return null;
            Match match = SessionIdPattern.Match(setCookieHeader);
            return match.Success ? match.Groups[1].Value : null;
        }

        internal static IList<HuaweiRouterDevice> ParseDevices(string body)
        {
            var devices = new Dictionary<string, HuaweiRouterDevice>(StringComparer.OrdinalIgnoreCase);
            if (String.IsNullOrWhiteSpace(body)) return devices.Values.ToList();

            foreach (Match match in DevicePattern.Matches(body))
            {
                string[] args = ParseJavaScriptArguments(match.Groups[1].Value);
                if (args.Length < 12) continue;

                IPAddress ip;
                if (!IPAddress.TryParse(args[1], out ip) ||
                    ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                    ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.Broadcast) ||
                    ip.GetAddressBytes()[0] == 0 || ip.GetAddressBytes()[0] >= 224)
                    continue;

                string mac = NormalizeMac(args[2]);
                if (String.IsNullOrEmpty(mac)) continue;

                string host = NormalizeHost(args[9]);
                var device = new HuaweiRouterDevice
                {
                    IpAddress = ip.ToString(),
                    MacAddress = mac,
                    Host = host,
                    Port = SafeValue(args[3]),
                    DeviceType = SafeValue(args[11])
                };
                devices[device.IpAddress] = device;
            }
            return devices.Values.OrderBy(d => d.IpAddress, StringComparer.Ordinal).ToList();
        }

        private static string[] ParseJavaScriptArguments(string raw)
        {
            string[] values = (raw ?? String.Empty).Split(',');
            for (int i = 0; i < values.Length; i++)
            {
                string value = values[i].Trim().Trim('"', '\'');
                values[i] = HexEscapePattern.Replace(value, m =>
                {
                    int code;
                    return Int32.TryParse(m.Groups[1].Value,
                        System.Globalization.NumberStyles.HexNumber,
                        System.Globalization.CultureInfo.InvariantCulture, out code)
                        ? ((char)code).ToString()
                        : m.Value;
                });
            }
            return values;
        }

        private static string NormalizeMac(string value)
        {
            string mac = (value ?? String.Empty).Trim().Replace('-', ':').ToLowerInvariant();
            if (!MacPattern.IsMatch(mac) || mac == "ff:ff:ff:ff:ff:ff" || mac == "00:00:00:00:00:00")
                return null;
            return mac;
        }

        private static string NormalizeHost(string value)
        {
            string host = (value ?? String.Empty).Trim();
            if (host.Length == 0 || host == "--" || host == "?" ||
                String.Equals(host, "unknown", StringComparison.OrdinalIgnoreCase))
                return "Unknown";
            if (host.Length > 253 || host.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
                return "Unknown";
            return host;
        }

        private static string SafeValue(string value)
        {
            return String.IsNullOrWhiteSpace(value) || value.Trim() == "--" ? String.Empty : value.Trim();
        }

        internal static bool IsPrivateIPv4(IPAddress address)
        {
            if (address == null || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
                return false;
            byte[] b = address.GetAddressBytes();
            return b[0] == 10 ||
                   (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                   (b[0] == 192 && b[1] == 168);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException("HuaweiRouterClient");
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed) return;
                _disposed = true;
                _sid = null;
                _http.Dispose();
            }
        }
    }

    public sealed class HuaweiRouterDevice
    {
        public string IpAddress { get; set; }
        public string MacAddress { get; set; }
        public string Host { get; set; }
        public string Port { get; set; }
        public string DeviceType { get; set; }
    }
}
