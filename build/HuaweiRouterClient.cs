using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net.Sockets;
using System.Net.Security;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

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
            @"new\s+(USERDeviceNew|USERDevice)\s*\(([^)]*)\)",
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
            // Huawei's anti-replay token can be bound to the TCP socket that
            // requested it. HttpClient connection pooling does not guarantee
            // that the next request uses that same socket. Keep one explicit
            // socket open for token retrieval AND the single login submission.
            using (var wire = new HuaweiPersistentHttpConnection(
                _host, _baseUri.Port, _baseUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)))
            {
                string preLoginCookie = BuildPreLoginCookie("english");
                HuaweiWireResponse tokenResponse = wire.Send(
                    "GET", "/asp/GetRandCount.asp", null, preLoginCookie, true);
                string token = ParseRandCountToken(tokenResponse.BodyText);
                string tokenMethod = "GET";

                // Some ISP builds expose the token endpoint as POST instead.
                // This fallback is still on the same socket and sends no credentials.
                if (String.IsNullOrEmpty(token) && !wire.IsClosed)
                {
                    tokenResponse = wire.Send(
                        "POST", "/asp/GetRandCount.asp", String.Empty, preLoginCookie, true);
                    token = ParseRandCountToken(tokenResponse.BodyText);
                    tokenMethod = "POST";
                }

                if (String.IsNullOrEmpty(token))
                    throw new InvalidOperationException(
                        "Huawei did not return a login token from GET or POST /asp/GetRandCount.asp. " +
                        "GET result: HTTP " + tokenResponse.StatusCode + "; response body did not contain a valid token. " +
                        "No router password was submitted.");

                if (wire.IsClosed)
                    throw new InvalidOperationException(
                        "The router closed the token connection before login. This firmware requires a persistent connection; " +
                        "the token cannot safely be submitted on a different socket.");

                string encodedPassword = Convert.ToBase64String(Encoding.UTF8.GetBytes(_password));
                var fields = new Dictionary<string, string>
                {
                    { "UserName", _username },
                    { "PassWord", encodedPassword },
                    { "Language", "english" },
                    { "x.X_HW_Token", token }
                };
                string formBody = String.Join("&", fields.Select(kv =>
                    WebUtility.UrlEncode(kv.Key) + "=" + WebUtility.UrlEncode(kv.Value)));

                // This is one credential submission only. Do not cycle through
                // cookie formats or passwords: Huawei ONTs can temporarily lock
                // the management login after repeated failures.
                HuaweiWireResponse loginResponse = wire.Send(
                    "POST", "/login.cgi", formBody, preLoginCookie, false);

                IList<string> setCookies = loginResponse.GetHeaderValues("Set-Cookie")
                    .Concat(loginResponse.GetHeaderValues("Set-Cookie2")).ToList();
                string allCookies = String.Join(";", setCookies);
                string sid = ParseSessionId(allCookies);
                int accountId = ParseSessionAccountId(allCookies);
                string cookie = ParseSessionCookie(setCookies);

                if (String.IsNullOrEmpty(sid))
                    throw new InvalidOperationException(
                        "/login.cgi returned HTTP " + loginResponse.StatusCode +
                        " but did not issue a session id. Token method: " + tokenMethod +
                        ". Response headers received: " + loginResponse.HeaderNames +
                        ". " + ExtractLoginFailureHint(loginResponse.BodyText) +
                        " The token request and login submission were sent over the same TCP connection.");

                if (accountId < 0)
                    throw new InvalidOperationException(
                        "/login.cgi issued an anonymous session (id=-1), not an authenticated account. " +
                        "The router accepted the HTTP request but did not authenticate this account.");

                _sid = sid;
                _sessionCookie = cookie;
            }
        }

        internal static string BuildPreLoginCookie(string language)
        {
            string safeLanguage = String.IsNullOrWhiteSpace(language) ? "english" : language.Trim();
            return "body=Language:" + safeLanguage + ":id=-1";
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

                request.Headers.TryAddWithoutValidation("User-Agent", "NetWatch/0.5.15");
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
                string constructor = match.Groups[1].Value;
                string[] args = ParseJavaScriptArguments(match.Groups[2].Value);

                // Standard Huawei USERDevice positional schema:
                // 0 Domain, 1 IpAddr, 2 MacAddr, 3 Port, 4 IpType,
                // 5 DevType, 6 DevStatus, 7 PortType, 8 Time, 9 HostName,
                // 10 IPv4Enabled, 11 IPv6Enabled, 12 DeviceType,
                // 13 UserDevAlias, 14 UserSpecifiedDeviceType, 15 LeaseTimeRemaining.
                // USERDevice adds TrafficSendRate / TrafficRecvRate at 16/17;
                // USERDeviceNew instead has RealMacAddr at index 16.
                if (args.Length < 10) continue;

                IPAddress ip;
                if (!IPAddress.TryParse(args[1], out ip) ||
                    ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                    ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.Broadcast) ||
                    ip.GetAddressBytes()[0] == 0 || ip.GetAddressBytes()[0] >= 224)
                    continue;

                bool isNew = String.Equals(constructor, "USERDeviceNew", StringComparison.OrdinalIgnoreCase);
                string mac = NormalizeMac(args[2]);
                if (String.IsNullOrEmpty(mac) && isNew && args.Length > 16)
                    mac = NormalizeMac(args[16]);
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
                    DevType = SafeValue(args[5]),
                    Status = NormalizeDeviceStatus(args[6]),
                    PortType = SafeValue(args[7]),
                    ConnectionDuration = SafeValue(args[8]),
                    DeviceType = args.Length > 12 ? SafeValue(args[12]) : String.Empty,
                    UserSpecifiedDeviceType = args.Length > 14 ? SafeValue(args[14]) : String.Empty,
                    RateFormat = RateFields(isNew,args),
                    LeaseTimeRemaining = args.Length > 15 ? ParseOptionalRate(args[15]) : null,
                    TrafficSendRateBytesPerSecond = !isNew && args.Length > 16 ? ParseOptionalRate(args[16]) : null,
                    TrafficReceiveRateBytesPerSecond = !isNew && args.Length > 17 ? ParseOptionalRate(args[17]) : null
                };
                devices[device.MacAddress] = device;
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

        internal static string NormalizeDeviceStatus(string value)
        {
            string status = (value ?? String.Empty).Trim();
            if (String.Equals(status, "online", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(status, "active", StringComparison.OrdinalIgnoreCase))
                return "Online";
            if (String.Equals(status, "offline", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(status, "inactive", StringComparison.OrdinalIgnoreCase))
                return "Offline";
            return "Not reported";
        }

        internal static string RateFields(bool newer,string[] args)
        {
            string prefix=(newer?"USERDeviceNew":"USERDevice")+" ("+args.Length+" fields) • ";
            if(newer)return prefix+"No verified rate mapping for this format";
            if(args.Length<17)return prefix+"Rate fields absent";
            if(args.Length==17)return prefix+"Only one rate field present";
            var sent=ParseOptionalRate(args[16]);
            var received=ParseOptionalRate(args[17]);
            if(!sent.HasValue || !received.HasValue)return prefix+"Empty or unrecognized rate value";
            return prefix+((sent.Value==0 && received.Value==0)?"Both rates zero":"Valid rate pair");
        }

        private static long? ParseOptionalRate(string value)
        {
            long parsed;
            if (String.IsNullOrWhiteSpace(value) ||
                !Int64.TryParse(value.Trim(), System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out parsed) ||
                parsed < 0)
                return null;
            return parsed;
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
        public string DevType { get; set; }
        public string Status { get; set; }
        public string PortType { get; set; }
        public string ConnectionDuration { get; set; }
        public string DeviceType { get; set; }
        public string UserSpecifiedDeviceType { get; set; }
        public long? LeaseTimeRemaining { get; set; }
        public string RateFormat { get; set; }
        public long? TrafficSendRateBytesPerSecond { get; set; }
        public long? TrafficReceiveRateBytesPerSecond { get; set; }
    }
    /// <summary>
    /// A tiny HTTP/1.1 client used only for the Huawei login bootstrap.
    /// It intentionally keeps the same TCP/TLS stream alive between
    /// GetRandCount.asp and login.cgi.
    /// </summary>
    internal sealed class HuaweiPersistentHttpConnection : IDisposable
    {
        private readonly TcpClient _client;
        private readonly Stream _stream;
        private readonly string _host;
        private bool _closed;
        private bool _disposed;

        public HuaweiPersistentHttpConnection(string host, int port, bool useHttps)
        {
            _host = host;
            _client = new TcpClient();
            _client.NoDelay = true;
            Task connectTask = _client.ConnectAsync(host, port);
            if (!connectTask.Wait(TimeSpan.FromSeconds(12)))
            {
                _client.Close();
                throw new TimeoutException("Timed out connecting to the Huawei router at " + host + ":" + port + ".");
            }
            connectTask.GetAwaiter().GetResult();
            NetworkStream network = _client.GetStream();
            network.ReadTimeout = 12000;
            network.WriteTimeout = 12000;

            if (useHttps)
            {
                var ssl = new SslStream(network, false);
                // Use normal Windows trust validation. Do not silently bypass
                // certificate validation for a router administration session.
                ssl.AuthenticateAsClient(host);
                ssl.ReadTimeout = 12000;
                ssl.WriteTimeout = 12000;
                _stream = ssl;
            }
            else
            {
                _stream = network;
            }
        }

        public bool IsClosed { get { return _closed || _disposed; } }

        public HuaweiWireResponse Send(string method, string path, string body, string cookie, bool ajax)
        {
            if (IsClosed) throw new IOException("The Huawei router closed the login connection.");
            if (String.IsNullOrEmpty(path) || path[0] != '/')
                throw new ArgumentException("Router request path must start with '/'.", "path");

            byte[] bodyBytes = body == null ? new byte[0] : Encoding.UTF8.GetBytes(body);
            string origin = "http" + (_stream is SslStream ? "s" : "") + "://" + _host;
            var headers = new StringBuilder();
            headers.Append(method).Append(' ').Append(path).Append(" HTTP/1.1\r\n");
            headers.Append("Host: ").Append(_host).Append("\r\n");
            headers.Append("User-Agent: Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36\r\n");
            headers.Append("Accept: ").Append(ajax ? "*/*" : "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8").Append("\r\n");
            headers.Append("Accept-Encoding: identity\r\n");
            headers.Append("Connection: keep-alive\r\n");
            headers.Append("Keep-Alive: timeout=10, max=20\r\n");
            headers.Append("Referer: ").Append(origin).Append("/\r\n");
            headers.Append("Origin: ").Append(origin).Append("\r\n");
            if (ajax)
                headers.Append("X-Requested-With: XMLHttpRequest\r\n");
            if (!String.IsNullOrEmpty(cookie))
                headers.Append("Cookie: ").Append(cookie).Append("\r\n");

            if (String.Equals(method, "POST", StringComparison.OrdinalIgnoreCase))
            {
                headers.Append("Content-Type: application/x-www-form-urlencoded\r\n");
                headers.Append("Content-Length: ").Append(bodyBytes.Length).Append("\r\n");
            }
            if (path.Equals("/login.cgi", StringComparison.OrdinalIgnoreCase))
            {
                headers.Append("Upgrade-Insecure-Requests: 1\r\n");
                headers.Append("Cache-Control: max-age=0\r\n");
            }
            headers.Append("\r\n");

            byte[] headerBytes = Encoding.ASCII.GetBytes(headers.ToString());
            _stream.Write(headerBytes, 0, headerBytes.Length);
            if (bodyBytes.Length > 0)
                _stream.Write(bodyBytes, 0, bodyBytes.Length);
            _stream.Flush();

            return ReadResponse();
        }

        private HuaweiWireResponse ReadResponse()
        {
            string statusLine = ReadLine();
            if (String.IsNullOrEmpty(statusLine))
                throw new IOException("The router closed the connection before returning an HTTP status line.");
            string[] statusParts = statusLine.Split(new[] { ' ' }, 3);
            int statusCode;
            if (statusParts.Length < 2 || !Int32.TryParse(statusParts[1], out statusCode))
                throw new IOException("The router returned an invalid HTTP status line.");

            var response = new HuaweiWireResponse { StatusCode = statusCode, StatusLine = statusLine };
            string line;
            int totalHeaderBytes = statusLine.Length;
            while (!String.IsNullOrEmpty(line = ReadLine()))
            {
                totalHeaderBytes += line.Length;
                if (totalHeaderBytes > 65536)
                    throw new IOException("The router returned oversized HTTP response headers.");
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string name = line.Substring(0, colon).Trim();
                string value = line.Substring(colon + 1).Trim();
                response.AddHeader(name, value);
            }

            string transferEncoding = response.GetHeader("Transfer-Encoding") ?? "";
            string contentLengthText = response.GetHeader("Content-Length");
            if (transferEncoding.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                response.BodyBytes = ReadChunkedBody();
            }
            else if (Int32.TryParse(contentLengthText, out int contentLength) && contentLength >= 0)
            {
                response.BodyBytes = ReadExact(contentLength);
            }
            else if (statusCode == 204 || statusCode == 304)
            {
                response.BodyBytes = new byte[0];
            }
            else if (response.ConnectionCloses)
            {
                response.BodyBytes = ReadUntilEnd();
                _closed = true;
            }
            else
            {
                throw new IOException(
                    "The router response did not include Content-Length or chunked transfer framing; " +
                    "the login connection cannot safely be reused.");
            }

            if (response.ConnectionCloses) _closed = true;
            response.BodyText = Encoding.UTF8.GetString(response.BodyBytes ?? new byte[0]).TrimStart('\uFEFF');
            response.HeaderNames = String.Join(", ", response.Headers.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
            return response;
        }

        private string ReadLine()
        {
            var bytes = new List<byte>();
            while (true)
            {
                int value = _stream.ReadByte();
                if (value < 0)
                {
                    if (bytes.Count == 0) return null;
                    break;
                }
                if (value == 10) break;
                if (value != 13) bytes.Add((byte)value);
                if (bytes.Count > 65536) throw new IOException("HTTP header line exceeded the safety limit.");
            }
            return Encoding.ASCII.GetString(bytes.ToArray());
        }

        private byte[] ReadExact(int count)
        {
            if (count < 0 || count > 8 * 1024 * 1024)
                throw new IOException("Router response body exceeded the 8 MB safety limit.");
            byte[] result = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = _stream.Read(result, offset, count - offset);
                if (read <= 0) throw new EndOfStreamException("The router closed the connection during an HTTP response body.");
                offset += read;
            }
            return result;
        }

        private byte[] ReadChunkedBody()
        {
            using (var output = new MemoryStream())
            {
                while (true)
                {
                    string line = ReadLine();
                    if (line == null) throw new EndOfStreamException("The router closed a chunked response unexpectedly.");
                    int semicolon = line.IndexOf(';');
                    string sizeText = (semicolon >= 0 ? line.Substring(0, semicolon) : line).Trim();
                    int size;
                    if (!Int32.TryParse(sizeText, System.Globalization.NumberStyles.HexNumber,
                        System.Globalization.CultureInfo.InvariantCulture, out size))
                        throw new IOException("The router returned an invalid chunk size.");
                    if (size == 0)
                    {
                        while (!String.IsNullOrEmpty(ReadLine())) { }
                        break;
                    }
                    if (output.Length + size > 8 * 1024 * 1024)
                        throw new IOException("Router response body exceeded the 8 MB safety limit.");
                    byte[] chunk = ReadExact(size);
                    output.Write(chunk, 0, chunk.Length);
                    string terminator = ReadLine();
                    if (terminator != "") throw new IOException("Invalid chunk terminator from router.");
                }
                return output.ToArray();
            }
        }

        private byte[] ReadUntilEnd()
        {
            using (var output = new MemoryStream())
            {
                byte[] buffer = new byte[4096];
                int read;
                while ((read = _stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Write(buffer, 0, read);
                    if (output.Length > 8 * 1024 * 1024)
                        throw new IOException("Router response body exceeded the 8 MB safety limit.");
                }
                return output.ToArray();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _stream.Dispose(); } catch { }
            try { _client.Close(); } catch { }
        }
    }

    internal sealed class HuaweiWireResponse
    {
        public int StatusCode { get; set; }
        public string StatusLine { get; set; }
        public string BodyText { get; set; }
        public byte[] BodyBytes { get; set; }
        public string HeaderNames { get; set; }
        public Dictionary<string, List<string>> Headers { get; private set; }
        public bool ConnectionCloses
        {
            get
            {
                string connection = GetHeader("Connection") ?? "";
                return connection.IndexOf("close", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        public HuaweiWireResponse()
        {
            Headers = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        }

        public void AddHeader(string name, string value)
        {
            List<string> values;
            if (!Headers.TryGetValue(name, out values))
            {
                values = new List<string>();
                Headers.Add(name, values);
            }
            values.Add(value);
        }

        public string GetHeader(string name)
        {
            List<string> values;
            return Headers.TryGetValue(name, out values) && values.Count > 0
                ? String.Join(",", values)
                : null;
        }

        public IList<string> GetHeaderValues(string name)
        {
            List<string> values;
            return Headers.TryGetValue(name, out values) ? (IList<string>)values : new List<string>();
        }
    }

}
