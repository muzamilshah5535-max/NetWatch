using System;
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace NetWatch
{
    /// <summary>
    /// Best-effort hostname discovery. It never fabricates a friendly name:
    /// DNS PTR is preferred, then the Windows NetBIOS name table is tried.
    /// A null result means the host did not expose a resolvable name.
    /// </summary>
    public static class DeviceNameResolver
    {
        private static readonly Regex NetbiosUniqueName = new Regex(
            @"^\\s*([A-Za-z0-9][A-Za-z0-9._-]{0,14})\\s+<00>\\s+UNIQUE\\b",
            RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.IgnoreCase);

        public static string Resolve(string ipText)
        {
            IPAddress address;
            if (!IPAddress.TryParse(ipText, out address) ||
                address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
                return null;

            string reverseDns = TryReverseDns(address);
            if (!String.IsNullOrWhiteSpace(reverseDns))
                return reverseDns;

            return TryNetbios(address);
        }

        private static string TryReverseDns(IPAddress address)
        {
            try
            {
                Task<IPHostEntry> lookup = Dns.GetHostEntryAsync(address);
                if (!lookup.Wait(TimeSpan.FromSeconds(2)))
                    return null;

                string host = lookup.Result == null ? null : lookup.Result.HostName;
                if (String.IsNullOrWhiteSpace(host))
                    return null;

                host = host.Trim().TrimEnd('.');
                IPAddress parsed;
                if (IPAddress.TryParse(host, out parsed))
                    return null;

                if (host.Length > 253 || host.IndexOfAny(new[] { '\\r', '\\n', '\\t' }) >= 0)
                    return null;

                return host;
            }
            catch
            {
                return null;
            }
        }

        private static string TryNetbios(IPAddress address)
        {
            try
            {
                string nbtstat = System.IO.Path.Combine(Environment.SystemDirectory, "nbtstat.exe");
                var start = new ProcessStartInfo
                {
                    FileName = nbtstat,
                    Arguments = "-A " + address,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                using (var process = Process.Start(start))
                {
                    if (process == null)
                        return null;

                    Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
                    if (!process.WaitForExit(2500))
                    {
                        try { process.Kill(); }
                        catch { }
                        return null;
                    }

                    if (!outputTask.Wait(500))
                        return null;

                    return ParseNetbiosName(outputTask.Result);
                }
            }
            catch
            {
                return null;
            }
        }

        // Kept internal so the offline regression test can cover real nbtstat output.
        internal static string ParseNetbiosName(string output)
        {
            if (String.IsNullOrWhiteSpace(output))
                return null;

            Match match = NetbiosUniqueName.Match(output);
            if (!match.Success)
                return null;

            string name = match.Groups[1].Value.Trim();
            if (String.Equals(name, "WORKGROUP", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(name, "MSHOME", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(name, "HOME", StringComparison.OrdinalIgnoreCase))
                return null;

            return name;
        }
    }
}
