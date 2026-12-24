using System;

namespace NetWatch.Tests
{
    internal static class DeviceNameResolverTests
    {
        private static int _passed;
        private static int _failed;

        private static void Check(string actual, string expected, string name)
        {
            bool ok = String.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
            if (ok) _passed++;
            else
            {
                _failed++;
                Console.WriteLine("FAIL: " + name + " (expected " + (expected ?? "<null>") +
                    ", got " + (actual ?? "<null>") + ")");
            }
        }

        private static void Main()
        {
            Check(DeviceNameResolver.ParseNetbiosName(
                "    DESKTOP-ABC123 <00> UNIQUE Registered\r\n"),
                "DESKTOP-ABC123", "extracts a Windows computer name");

            Check(DeviceNameResolver.ParseNetbiosName(
                "    WORKGROUP <00> GROUP Registered\r\n    OFFICEPC <00> UNIQUE Registered\r\n"),
                "OFFICEPC", "ignores the workgroup and finds the unique host name");

            Check(DeviceNameResolver.ParseNetbiosName(
                "    WORKGROUP <00> GROUP Registered\r\n"),
                null, "does not mistake a workgroup for a device name");

            Check(DeviceNameResolver.ParseNetbiosName(
                "    OFFICEPC <20> UNIQUE Registered\r\n"),
                null, "does not accept a file-server service entry without the host suffix");

            Check(DeviceNameResolver.ParseNetbiosName(null),
                null, "handles empty command output");

            Console.WriteLine("Device-name parser tests: " + _passed + " passed, " + _failed + " failed.");
            Environment.ExitCode = _failed == 0 ? 0 : 1;
        }
    }
}
