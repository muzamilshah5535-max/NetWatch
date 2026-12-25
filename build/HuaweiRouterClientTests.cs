using System;
using System.Collections.Generic;
using System.Linq;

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

        private static void Main()
        {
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
                "new USERDevice(\"InternetGatewayDevice.LANDevice.1.Hosts.Host.2\",\"192.168.100.22\",\"AA:BB:CC:DD:EE:02\",\"LAN1\",\"4\",\"1\",\"1\",\"0\",\"\",\"DESKTOP-OFFICE\",\"0\",\"Computer\");" +
                "new USERDevice(\"InternetGatewayDevice.LANDevice.1.Hosts.Host.3\",\"192.168.100.23\",\"aa:bb:cc:dd:ee:03\",\"SSID1\",\"4\",\"1\",\"1\",\"0\",\"\",\"PHONE\\x2cLIVINGROOM\",\"0\",\"Mobile\");" +
                "new USERDevice(\"InternetGatewayDevice.LANDevice.1.Hosts.Host.4\",\"192.168.100.24\",\"--\",\"SSID1\",\"4\",\"1\",\"1\",\"0\",\"\",\"NO-MAC\",\"0\",\"Mobile\");" +
                "new USERDevice(\"InternetGatewayDevice.LANDevice.1.Hosts.Host.5\",\"255.255.255.255\",\"aa:bb:cc:dd:ee:05\",\"LAN1\",\"4\",\"1\",\"1\",\"0\",\"\",\"BROADCAST\",\"0\",\"Computer\");" +
                "new USERDeviceNew(\"InternetGatewayDevice.LANDevice.1.Hosts.Host.6\",\"192.168.100.25\",\"aa:bb:cc:dd:ee:06\",\"SSID5\",\"4\",\"1\",\"1\",\"0\",\"\",\"--\",\"0\",\"Mobile\",\"\",\"PHONE-KITCHEN\",\"\",\"\");" +
                "</script>";
            IList<HuaweiRouterDevice> devices = HuaweiRouterClient.ParseDevices(page);
            Check(devices.Count == 3, "filters invalid MAC and limited-broadcast rows while accepting USERDeviceNew");
            Check(devices.Any(d => d.IpAddress == "192.168.100.22" && d.Host == "DESKTOP-OFFICE" &&
                d.MacAddress == "aa:bb:cc:dd:ee:02" && d.Port == "LAN1" && d.DeviceType == "Computer"),
                "maps hostname, IP, MAC, port and device type");
            Check(devices.Any(d => d.IpAddress == "192.168.100.23" && d.Host == "PHONE,LIVINGROOM"),
                "decodes escaped commas in hostnames");
            Check(devices.Any(d => d.IpAddress == "192.168.100.25" && d.Host == "PHONE-KITCHEN"),
                "uses the Huawei user alias when the reported hostname is blank");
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