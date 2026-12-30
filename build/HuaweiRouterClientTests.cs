using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;

namespace NetWatch.Tests
{
    internal static class HuaweiRouterClientTests
    {
        private static int _passed;
        private static int _failed;

        private static void Check(bool condition, string name)
        {
            if (condition) _passed++;
            else
            {
                _failed++;
                Console.WriteLine("FAIL: " + name);
            }
        }

        private static void TestPersistentHuaweiConnection()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            string firstRequest = null;
            string secondRequest = null;
            Exception serverError = null;
            var done = new ManualResetEvent(false);

            Thread server = new Thread(() =>
            {
                try
                {
                    using (TcpClient accepted = listener.AcceptTcpClient())
                    using (NetworkStream stream = accepted.GetStream())
                    {
                        firstRequest = ReadTestHttpRequest(stream);
                        WriteTestHttpResponse(stream, "HTTP/1.1 200 OK", "", "0123456789abcdef0123456789abcdef");
                        secondRequest = ReadTestHttpRequest(stream);
                        WriteTestHttpResponse(stream, "HTTP/1.1 200 OK",
                            "Set-Cookie: Cookie=sid=0123456789abcdef0123456789abcdef:Language:english:id=1; path=/\r\n",
                            "login-ok");
                    }
                }
                catch (Exception ex) { serverError = ex; }
                finally { done.Set(); }
            });
            server.IsBackground = true;
            server.Start();

            try
            {
                using (var connection = new HuaweiPersistentHttpConnection("127.0.0.1", port, false))
                {
                    HuaweiWireResponse token = connection.Send("GET", "/asp/GetRandCount.asp", null, "body=Language:english:id=-1", true);
                    HuaweiWireResponse login = connection.Send("POST", "/login.cgi",
                        "UserName=test&PassWord=dGVzdA%3D%3D&Language=english&x.X_HW_Token=0123456789abcdef0123456789abcdef",
                        "body=Language:english:id=-1", false);

                    Check(token.StatusCode == 200 && token.BodyText == "0123456789abcdef0123456789abcdef",
                        "persistent router connection reads the token response");
                    Check(login.StatusCode == 200 && login.GetHeaderValues("Set-Cookie").Count == 1,
                        "persistent router connection reads the login session cookie");
                }

                if (!done.WaitOne(TimeSpan.FromSeconds(5)))
                    Check(false, "router login requests complete on one TCP connection");
                else
                {
                    Check(serverError == null, "mock router accepts both requests on one socket");
                    Check(firstRequest != null && firstRequest.StartsWith("GET /asp/GetRandCount.asp HTTP/1.1"),
                        "token request is sent first");
                    Check(firstRequest != null &&
                        firstRequest.IndexOf("Cookie: body=Language:english:id=-1", StringComparison.OrdinalIgnoreCase) >= 0,
                        "token request includes the Huawei pre-login cookie");
                    Check(secondRequest != null && secondRequest.StartsWith("POST /login.cgi HTTP/1.1"),
                        "login submission is sent second on the same accepted socket");
                    Check(secondRequest != null &&
                        secondRequest.IndexOf("Cookie: body=Language:english:id=-1", StringComparison.OrdinalIgnoreCase) >= 0,
                        "login request includes the expected Huawei pre-login cookie");
                }
            }
            catch (Exception ex)
            {
                Check(false, "persistent Huawei request test: " + ex.Message);
            }
            finally
            {
                listener.Stop();
                done.Dispose();
            }
        }

        private static string ReadTestHttpRequest(NetworkStream stream)
        {
            var header = new StringBuilder();
            int state = 0;
            while (state < 4)
            {
                int b = stream.ReadByte();
                if (b < 0) throw new EndOfStreamException("client closed before next request");
                header.Append((char)b);
                if ((state == 0 || state == 2) && b == 13) state++;
                else if ((state == 1 || state == 3) && b == 10) state++;
                else state = b == 13 ? 1 : 0;
            }

            string text = header.ToString();
            Match contentLengthMatch = Regex.Match(text, @"(?im)^Content-Length:\s*(\d+)");
            int contentLength = contentLengthMatch.Success ? Int32.Parse(contentLengthMatch.Groups[1].Value) : 0;
            var body = new byte[contentLength];
            int offset = 0;
            while (offset < contentLength)
            {
                int read = stream.Read(body, offset, contentLength - offset);
                if (read <= 0) throw new EndOfStreamException("request body truncated");
                offset += read;
            }
            return text + Encoding.UTF8.GetString(body);
        }

        private static void WriteTestHttpResponse(NetworkStream stream, string statusLine, string extraHeaders, string body)
        {
            byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
            string header = statusLine + "\r\n" +
                "Content-Length: " + bodyBytes.Length + "\r\n" +
                "Connection: keep-alive\r\n" + extraHeaders + "\r\n";
            byte[] headerBytes = Encoding.ASCII.GetBytes(header);
            stream.Write(headerBytes, 0, headerBytes.Length);
            stream.Write(bodyBytes, 0, bodyBytes.Length);
            stream.Flush();
        }

        private static void Main()
        {
            TestPersistentHuaweiConnection();
            string tokenPage = "<script>function GetRandCnt() { return '0123456789abcdef0123456789abcdef'; }</script>";
            Check(HuaweiRouterClient.ParseLoginToken(tokenPage) == "0123456789abcdef0123456789abcdef",
                "extracts the legacy Huawei login token");
            Check(HuaweiRouterClient.ParseLoginToken("<html>different firmware</html>") == null,
                "rejects a missing legacy login token");

            Check(HuaweiRouterClient.BuildPreLoginCookie("english") == "body=Language:english:id=-1",
                "uses the HG8145V5-tested raw pre-login Cookie header value");
            Check(HuaweiRouterClient.ParseRandCountToken("\uFEFF0123456789abcdef0123456789abcdef\r\n") ==
                "0123456789abcdef0123456789abcdef",
                "extracts the newer GetRandCount.asp token response");
            Check(HuaweiRouterClient.ParseRandCountToken("\"0123456789abcdef\"") == "0123456789abcdef",
                "accepts a quoted GetRandCount token");
            Check(HuaweiRouterClient.ParseRandCountToken("<html>forbidden</html>") == null,
                "rejects HTML in place of a GetRandCount token");

            string sid = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
            Check(HuaweiRouterClient.ParseSessionId("sid=" + sid + "; Path=/") == sid,
                "extracts the router session id");
            Check(HuaweiRouterClient.ParseSessionId("sid=0123456789abcdef; Path=/") == "0123456789abcdef",
                "accepts shorter firmware session identifiers");
            Check(HuaweiRouterClient.ParseSessionId("Path=/; other=value") == null,
                "rejects a missing session id");
            Check(HuaweiRouterClient.ParseSessionAccountId("Cookie=sid=" + sid + ":Language:english:id=1") == 1,
                "recognizes an authenticated session account");
            Check(HuaweiRouterClient.ParseSessionAccountId("Cookie=sid=" + sid + ":Language:english:id=-1") == -1,
                "recognizes an anonymous session and rejects it");

            IList<string> cookies = new[] { "Cookie=sid=" + sid + ":Language:english:id=1; Path=/; HttpOnly" };
            Check(HuaweiRouterClient.ParseSessionCookie(cookies) == "Cookie=sid=" + sid + ":Language:english:id=1",
                "preserves the Huawei session cookie rather than rebuilding it");

            IList<string> cookieCandidates = HuaweiRouterClient.BuildSessionCookieCandidates(
                "Cookie=sid=" + sid + ":Language:english:id=1", sid);
            Check(cookieCandidates.Count == 3 &&
                cookieCandidates[0] == "Cookie=sid=" + sid + ":Language:english:id=1" &&
                cookieCandidates[1] == "Cookie=sid=" + sid + ":Login:id=1" &&
                cookieCandidates.Any(x => x == "sid=" + sid),
                "provides known Huawei session-cookie variants as fallback");

            string page = "<script>" +
                "new USERDevice(\"InternetGatewayDevice.LANDevice.1.Hosts.Host.2\",\"192.168.100.22\",\"AA:BB:CC:DD:EE:02\",\"LAN1\",\"IPv4\",\"Desktop\",\"Online\",\"ETH\",\"0:31\",\"DESKTOP-OFFICE\",\"1\",\"1\",\"Computer\",\"\",\"0\",\"3600\",\"128000\",\"512000\");" +
                "new USERDevice(\"InternetGatewayDevice.LANDevice.1.Hosts.Host.3\",\"192.168.100.23\",\"aa:bb:cc:dd:ee:03\",\"SSID1\",\"IPv4\",\"Mobile\",\"Offline\",\"WIFI\",\"\",\"PHONE\\x2cLIVINGROOM\",\"1\",\"1\",\"Mobile\",\"\",\"0\",\"0\",\"0\",\"0\");" +
                "new USERDevice(\"InternetGatewayDevice.LANDevice.1.Hosts.Host.4\",\"192.168.100.24\",\"--\",\"SSID1\",\"IPv4\",\"Mobile\",\"Online\",\"WIFI\",\"\",\"NO-MAC\",\"1\",\"1\",\"Mobile\",\"\",\"0\",\"0\",\"0\",\"0\");" +
                "new USERDevice(\"InternetGatewayDevice.LANDevice.1.Hosts.Host.5\",\"255.255.255.255\",\"aa:bb:cc:dd:ee:05\",\"LAN1\",\"IPv4\",\"Desktop\",\"Online\",\"ETH\",\"\",\"BROADCAST\",\"1\",\"1\",\"Computer\",\"\",\"0\",\"0\",\"0\",\"0\");" +
                "new USERDeviceNew(\"InternetGatewayDevice.LANDevice.1.Hosts.Host.6\",\"192.168.100.25\",\"--\",\"SSID5\",\"IPv4\",\"Mobile\",\"Offline\",\"WIFI\",\"\",\"--\",\"1\",\"1\",\"Mobile\",\"PHONE-KITCHEN\",\"0\",\"0\",\"aa:bb:cc:dd:ee:26\");" +
                "</script>";
            IList<HuaweiRouterDevice> devices = HuaweiRouterClient.ParseDevices(page);
            Check(devices.Any(d=>d.RateFormat.Contains("Valid rate pair")), "valid pair recognized");
            Check(devices.Any(d=>d.RateFormat.Contains("Both rates zero")), "zero is not missing");
            Check(devices.Any(d=>d.RateFormat.Contains("No verified rate mapping")), "new schema MAC excluded");
            Check(HuaweiRouterClient.RateFields(false,new string[16]).Contains("absent"),"short schema");
            Check(HuaweiRouterClient.RateFields(false,new string[17]).Contains("Only one"),"partial schema");
            Check(HuaweiRouterClient.RateFields(false,new string[18]).Contains("unrecognized"),"empty rates");
            Check(devices.Count == 3, "filters invalid MAC and limited-broadcast rows while accepting USERDeviceNew");
            Check(devices.Any(d => d.IpAddress == "192.168.100.22" && d.Host == "DESKTOP-OFFICE" &&
                d.MacAddress == "aa:bb:cc:dd:ee:02" && d.Port == "LAN1" && d.DeviceType == "Computer"),
                "maps hostname, IP, MAC, port and device type");
            Check(devices.Any(d => d.IpAddress == "192.168.100.23" && d.Host == "PHONE,LIVINGROOM"),
                "decodes escaped commas in hostnames");
            Check(devices.Any(d => d.IpAddress == "192.168.100.25" && d.Host == "PHONE-KITCHEN"),
                "uses the Huawei user alias when the reported hostname is blank");
            Check(devices.Any(d => d.IpAddress == "192.168.100.22" &&
                d.Status == "Online" && d.DevType == "Desktop" && d.PortType == "ETH" &&
                d.ConnectionDuration == "0:31" && d.DeviceType == "Computer"),
                "maps DevType, DevStatus, PortType, Time and DeviceType using Huawei's positional schema");
            Check(devices.Any(d => d.IpAddress == "192.168.100.23" &&
                d.Status == "Offline" && d.PortType == "WIFI"),
                "reads offline status from argument 6 and Wi-Fi link type from argument 7");
            Check(devices.Any(d => d.IpAddress == "192.168.100.22" &&
                d.TrafficSendRateBytesPerSecond == 128000 &&
                d.TrafficReceiveRateBytesPerSecond == 512000),
                "reads optional per-device traffic rates from USERDevice argument 16 and 17");
            Check(devices.Any(d => d.IpAddress == "192.168.100.25" &&
                d.MacAddress == "aa:bb:cc:dd:ee:26"),
                "uses USERDeviceNew RealMacAddr when the primary MAC is missing");
            Check(HuaweiRouterClient.NormalizeDeviceStatus("unexpected") == "Not reported",
                "does not guess when the router returns an unknown device status");
            Check(HuaweiRouterClient.NormalizeDeviceStatus("ACTIVE") == "Online" &&
                HuaweiRouterClient.NormalizeDeviceStatus("inactive") == "Offline",
                "recognizes active/inactive variants used by Huawei firmware");
            Check(HuaweiRouterClient.ParseDevices("<html>no device list</html>").Count == 0,
                "handles empty response content");

            Check(HuaweiRouterClient.IsPrivateIPv4(System.Net.IPAddress.Parse("192.168.100.1")),
                "accepts a private IPv4 router address");
            Check(HuaweiRouterClient.IsPrivateIPv4(System.Net.IPAddress.Parse("10.0.0.1")),
                "accepts the 10/8 private range");
            Check(!HuaweiRouterClient.IsPrivateIPv4(System.Net.IPAddress.Parse("8.8.8.8")),
                "rejects a public address");

            Console.WriteLine("Huawei router parser tests: " + _passed + " passed, " + _failed + " failed.");
            Environment.ExitCode = _failed == 0 ? 0 : 1;
        }
    }
}
