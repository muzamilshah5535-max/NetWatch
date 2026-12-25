using System;
using System.Net;

namespace NetWatch.Tests
{
    internal static class NetworkDiscoveryTests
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
            IPAddress local = IPAddress.Parse("192.168.100.22");
            IPAddress mask = IPAddress.Parse("255.255.255.0");
            Check(ArpScanner.IsBroadcastOrNonUnicast(IPAddress.Parse("192.168.100.255"), local, mask, "aa:bb:cc:dd:ee:ff"),
                "filters the subnet broadcast address");
            Check(ArpScanner.IsBroadcastOrNonUnicast(IPAddress.Parse("255.255.255.255"), local, mask, "aa:bb:cc:dd:ee:ff"),
                "filters the limited broadcast address");
            Check(ArpScanner.IsBroadcastOrNonUnicast(IPAddress.Parse("224.0.0.1"), local, mask, "aa:bb:cc:dd:ee:ff"),
                "filters an IPv4 multicast address");
            Check(ArpScanner.IsBroadcastOrNonUnicast(IPAddress.Parse("192.168.100.44"), local, mask, "ff:ff:ff:ff:ff:ff"),
                "filters a broadcast MAC address");
            Check(!ArpScanner.IsBroadcastOrNonUnicast(IPAddress.Parse("192.168.100.44"), local, mask, "aa:bb:cc:dd:ee:44"),
                "keeps a normal LAN host");
            Console.WriteLine("Network discovery tests: " + _passed + " passed, " + _failed + " failed.");
            Environment.ExitCode = _failed == 0 ? 0 : 1;
        }
    }
}
