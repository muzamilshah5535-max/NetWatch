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
    /// Read-only Huawei HG8145V5 / GI2907V5 client.
    /// Supports both the /asp/GetRandCount.asp and legacy /login.asp login flows.
    /// Credentials and session cookies stay in memory; no router write endpoints exist.
    /// </summary>
    public sealed class HuaweiRouterClient : IDisposable
    {
        private static readonly Regex LoginTokenPattern = new Regex(
            @"GetRandCnt\s*\(\)\s*\{\s*return\s+'([0-9a-f]{32})'",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex SessionIdPattern = new Regex(
            @"sid=([0-9a-f]{8,128})",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex DevicePattern = new Regex(
            @"new\s+USERDevice(?:New)?\s*\(([^)]*)\)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RandCountTokenPattern = new Regex(
            @"^[0-9a-f]{16,128}$",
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
        private string _sessionCookie;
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
                UseCookies = false,
                UseProxy = false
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

                string body = SendWithSession(HttpMethod.Post, "/html/bbsp/common/GetLanUserDevInfo.asp");
                if (LooksLikeLoginPage(body))
                {
                    _sid = null;
                    _sessionCookie = null;
                    LoginCore();
                    body = SendWithSession(HttpMethod.Post, "/html/bbsp/common/GetLanUserDevInfo.asp");
                }

                if (LooksLikeLoginPage(body))
                    throw new InvalidOperationException("The router returned its login page instead of the device list. The login session was not accepted by this firmware.");

                if (body.IndexOf("USERDevice", StringComparison.OrdinalIgnoreCase) < 0)
                    throw new InvalidOperationException("The router login succeeded, but its device-list response did not contain USERDevice rows. This firmware may use a different device-list format.");

                return ParseDevices(body);
            }
        }

        private void LoginCore()
        {
            string token;
            try
            {
                token = GetRandCountToken();
            }
            catch (Exception tokenError)
            {
                // Only fall back to the legacy page-token flow when the public
                // token endpoint itself is unavailable. Do not submit a second
                // set of credentials after login.cgi has already rejected the
                // first attempt; Huawei firmware may temporarily lock accounts.
                try
                {
                    LoginWithLegacyLoginPage();
                    return;
                }
                catch (Exception legacyError)
                {
                    throw new InvalidOperationException(
                        "Could not obtain a Huawei login token. GetRandCount endpoint: " +
                        tokenError.Message + " Legacy /login.asp endpoint: " + legacyError.Message);
                }
            }

            // On HG8145V5 firmware the web UI sends this exact pre-login cookie
            // on BOTH the token request and login.cgi. The older NetWatch builds
            // used an extra ':Language:' segment and omitted the token-request
            // cookie, which caused HTTP 200 responses without an authenticated
            // session being issued.
            SubmitLogin(token, BuildPreLoginCookie("english"), true);
        }

        private string GetRandCountToken()
        {
            string preLoginCookie = BuildPreLoginCookie("english");
            string token;
            using (var content = new FormUrlEncodedContent(new Dictionary<string, string>()))
            using (var response = Send(HttpMethod.Post, "/asp/GetRandCount.asp", content, preLoginCookie))
            {
                string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException("/asp/GetRandCount.asp returned HTTP " +
                        (int)response.StatusCode + " (" + response.ReasonPhrase + ").");
                token = ParseRandCountToken(body);
            }

            if (String.IsNullOrEmpty(token))
                throw new InvalidOperationException("/asp/GetRandCount.asp did not return a valid login token.");
            return token;
        }

        internal static string BuildPreLoginCookie(string language)
        {
            string safeLanguage = String.IsNullOrWhiteSpace(language) ? "english" : language.Trim();
            return "Cookie=body:" + safeLanguage + ":id=-1";
        }

        private void LoginWithLegacyLoginPage()
        {
            string loginPage;
            using (var response = Send(HttpMethod.Get, "/login.asp", null, null))
            {
                loginPage = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException("/login.asp returned HTTP " +
                        (int)response.StatusCode + " (" + response.ReasonPhrase + ").");
            }

            string token = ParseLoginToken(loginPage);
            if (String.IsNullOrEmpty(token))
                throw new InvalidOperationException("/login.asp did not contain the expected GetRandCnt() token.");
            SubmitLogin(token, null, false);
        }

        private void SubmitLogin(string token, string preLoginCookie, bool includeLanguage)
        {
            string encodedPassword = Convert.ToBase64String(Encoding.UTF8.GetBytes(_password));
            var fields = new Dictionary<string, string>
            {
                { "UserName", _username },
                { "PassWord", encodedPassword },
                { "x.X_HW_Token", token }
            };
            if (includeLanguage)
                fields.Add("Language", "english");

            IList<string> setCookies;
            int loginStatus;
            string responseBody;
            using (var content = new FormUrlEncodedContent(fields))
            using (var response = Send(HttpMethod.Post, "/login.cgi", content, preLoginCookie))
            {
                responseBody = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                setCookies = ReadSessionCookieHeaders(response);
                loginStatus = (int)response.StatusCode;
            }

            string allCookies = String.Join(";", setCookies);
            string sid = ParseSessionId(allCookies);
            string cookie = ParseSessionCookie(setCookies);
            int accountId = ParseSessionAccountId(allCookies);
            if (String.IsNullOrEmpty(sid))
                throw new InvalidOperationException("/login.cgi returned HTTP " + loginStatus +
                    " but supplied no sid in Set-Cookie or Set-Cookie2. " +
                    ExtractLoginFailureHint(responseBody) +
                    " This build sends the HG8145V5-tested pre-login cookie on both requests.");
            if (accountId < 0)
                throw new InvalidOperationException("/login.cgi returned an anonymous Huawei session (id=-1), not an authenticated account. Verify that the username and password are the same web-management credentials that successfully sign in to this router. Do not keep retrying; some Huawei firmware temporarily locks an account after repeated failures.");

            _sid = sid;
            _sessionCookie = cookie;
        }

        private string SendWithSession(HttpMethod method, string path)
        {
            var cookies = BuildSessionCookieCandidates(_sessionCookie, _sid);
            string lastFailure = "no session cookie was available";

            foreach (string cookie in cookies)
            {
                using (var emptyContent = method == HttpMethod.Post ? new ByteArrayContent(new byte[0]) : null)
                using (var response = Send(method, path, emptyContent, cookie))
                {
                    string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    if (response.IsSuccessStatusCode && !LooksLikeLoginPage(body) &&
                        body.IndexOf("USERDevice", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _sessionCookie = cookie;
                        return body;
                    }

                    lastFailure = "device-list request returned HTTP " + (int)response.StatusCode +
                        " (" + response.ReasonPhrase + ")" +
                        (LooksLikeLoginPage(body) ? " and the router returned its login page" : ".");
                    if ((int)response.StatusCode >= 500)
                        break;
                }
            }

            throw new InvalidOperationException("Huawei authenticated device-list request failed: " + lastFailure +
                " The router may require a different session-cookie format or device-list endpoint.");
        }

        private HttpResponseMessage Send(HttpMethod method, string path, HttpContent content, string cookie)
        {
            using (var request = new HttpRequestMessage(method, new Uri(_baseUri, path)))
            {
                request.Version = System.Net.HttpVersion.Version11;
                if (content != null) request.Content = content;
                if (path.EndsWith("GetLanUserDevInfo.asp", StringComparison.OrdinalIgnoreCase) &&
                    request.Content != null)
                    request.Content.Headers.TryAddWithoutValidation("Content-Type", "application/x-www-form-urlencoded");
                if (!String.IsNullOrEmpty(cookie))
                    request.Headers.TryAddWithoutValidation("Cookie", cookie);

                request.Headers.TryAddWithoutValidation("User-Agent", "NetWatch/0.5.8");
                request.Headers.TryAddWithoutValidation("Connection", "keep-alive");
                request.Headers.TryAddWithoutValidation("Accept-Encoding", "identity");

                string origin = _baseUri.GetLeftPart(UriPartial.Authority);
                if (path.Equals("/asp/GetRandCount.asp", StringComparison.OrdinalIgnoreCase))
                {
                    request.Headers.TryAddWithoutValidation("Referer", origin + "/");
                    request.Headers.TryAddWithoutValidation("Origin", origin);
                    request.Headers.TryAddWithoutValidation("X-Requested-With", "XMLHttpRequest");
                    request.Headers.TryAddWithoutValidation("Accept", "*/*");
                }
                else if (path.Equals("/login.cgi", StringComparison.OrdinalIgnoreCase))
                {
                    request.Headers.TryAddWithoutValidation("Referer", origin + "/");
                    request.Headers.TryAddWithoutValidation("Origin", origin);
                    request.Headers.TryAddWithoutValidation("Upgrade-Insecure-Requests", "1");
                    request.Headers.TryAddWithoutValidation("Cache-Control", "max-age=0");
                    request.Headers.TryAddWithoutValidation("Accept",
                        "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
                }
                else if (path.EndsWith("GetLanUserDevInfo.asp", StringComparison.OrdinalIgnoreCase))
                {
                    request.Headers.TryAddWithoutValidation("Referer", origin + "/CustomApp/mainpage.asp");
                    request.Headers.TryAddWithoutValidation("Origin", origin);
                    request.Headers.TryAddWithoutValidation("X-Requested-With", "XMLHttpRequest");
                    request.Headers.TryAddWithoutValidation("Accept", "*/*");
                }

                return _http.SendAsync(request).GetAwaiter().GetResult();
            }
        }

        internal static string ExtractLoginFailureHint(string body)
        {
            if (String.IsNullOrWhiteSpace(body))
                return "The router returned an empty response body.";
            Match code = Regex.Match(body,
                @"(?:ErrCode|errorCode|error)[^0-9a-zA-Z]*(0x[0-9a-f]+)",
                RegexOptions.IgnoreCase);
            if (code.Success)
                return "The router reported error code " + code.Groups[1].Value + ".";
            if (body.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0 ||
                body.IndexOf("username", StringComparison.OrdinalIgnoreCase) >= 0 ||
                body.IndexOf("login failed", StringComparison.OrdinalIgnoreCase) >= 0)
                return "The response contains a login/account failure message (the message text is not copied to avoid exposing session data).";
            return "The router sent a normal HTTP response but did not issue a session cookie; this can indicate a firmware-specific challenge, a rejected account, or a temporary login lockout.";
        }

        private static bool LooksLikeLoginPage(string body)
        {
            return !String.IsNullOrEmpty(body) &&
                (LoginTokenPattern.IsMatch(body) ||
                 body.IndexOf("login.cgi", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        internal static string ParseLoginToken(string body)
        {
            if (String.IsNullOrEmpty(body)) return null;
            Match match = LoginTokenPattern.Match(body);
            return match.Success ? match.Groups[1].Value : null;
        }

        internal static string ParseRandCountToken(string body)
        {
            if (String.IsNullOrWhiteSpace(body)) return null;
            string token = body.Trim().Trim('\uFEFF', '"', '\'');
            return RandCountTokenPattern.IsMatch(token) ? token : null;
        }

        internal static string ParseSessionId(string setCookieHeader)
        {
            if (String.IsNullOrEmpty(setCookieHeader)) return null;
            Match match = SessionIdPattern.Match(setCookieHeader);
            return match.Success ? match.Groups[1].Value : null;
        }

        internal static int ParseSessionAccountId(string setCookieHeader)
        {
            if (String.IsNullOrEmpty(setCookieHeader)) return -1;
            Match match = Regex.Match(setCookieHeader, @":id=(-?\d+)", RegexOptions.IgnoreCase);
            int accountId;
            return match.Success && Int32.TryParse(match.Groups[1].Value, out accountId)
                ? accountId
                : -1;
        }

        private static IList<string> ReadSessionCookieHeaders(HttpResponseMessage response)
        {
            var values = new List<string>();
            if (response == null) return values;
            IEnumerable<string> headers;
            if (response.Headers.TryGetValues("Set-Cookie", out headers))
                values.AddRange(headers);
            if (response.Headers.TryGetValues("Set-Cookie2", out headers))
                values.AddRange(headers);
            return values;
        }

        internal static string ParseSessionCookie(IEnumerable<string> setCookieHeaders)
        {
            if (setCookieHeaders == null) return null;
            foreach (string header in setCookieHeaders)
            {
                if (String.IsNullOrWhiteSpace(header) || !SessionIdPattern.IsMatch(header))
                    continue;
                int semicolon = header.IndexOf(';');
                return (semicolon >= 0 ? header.Substring(0, semicolon) : header).Trim();
            }
            return null;
        }

        internal static IList<string> BuildSessionCookieCandidates(string setCookie, string sid)
        {
            var result = new List<string>();
            Action<string> add = value =>
            {
                if (!String.IsNullOrWhiteSpace(value) &&
                    !result.Contains(value, StringComparer.Ordinal))
                    result.Add(value);
            };

            add(setCookie);
            if (!String.IsNullOrWhiteSpace(sid))
            {
                add("Cookie=sid=" + sid + ":Language:english:id=1");
                add("Cookie=sid=" + sid + ":Login:id=1");
                add("sid=" + sid);
            }
            return result;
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
                if (String.Equals(host, "Unknown", StringComparison.OrdinalIgnoreCase) && args.Length > 13)
                {
                    string routerAlias = NormalizeHost(args[13]);
                    if (!String.Equals(routerAlias, "Unknown", StringComparison.OrdinalIgnoreCase))
                        host = routerAlias;
                }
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
                _sessionCookie = null;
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