using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NetWatch
{
    /// <summary>
    /// Stores DNS metadata locally. The six-column format adds event-time MAC
    /// and device-name attribution; the reader remains compatible with the
    /// original four-column CSV file.
    /// </summary>
    public sealed class DomainEventStore
    {
        private static readonly object Sync = new object();
        private const string CurrentHeader = "timestamp,device_ip,domain,record_type,device_mac,device_name";
        private const string LegacyHeader = "timestamp,device_ip,domain,record_type";
        private readonly string _filePath;

        public DomainEventStore()
            : this(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NetWatch", "domains.csv"))
        {
        }

        public DomainEventStore(string filePath)
        {
            if (String.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("A DNS event history path is required.", "filePath");
            _filePath = filePath;
        }

        public void Append(DomainEvent item)
        {
            if (item == null) throw new ArgumentNullException("item");
            lock (Sync)
            {
                string folder = Path.GetDirectoryName(_filePath);
                if (!String.IsNullOrWhiteSpace(folder))
                    Directory.CreateDirectory(folder);

                UpgradeLegacyHeader();
                bool writeHeader = !File.Exists(_filePath) || new FileInfo(_filePath).Length == 0;
                using (var writer = new StreamWriter(_filePath, true, new UTF8Encoding(false)))
                {
                    if (writeHeader) writer.WriteLine(CurrentHeader);
                    writer.WriteLine(String.Join(",", new[]
                    {
                        Csv(item.Timestamp.ToString("o", CultureInfo.InvariantCulture)),
                        Csv(item.DeviceIp),
                        Csv(item.Domain),
                        Csv(item.RecordType),
                        Csv(item.DeviceMac),
                        Csv(item.DeviceName)
                    }));
                }
            }
        }

        public List<DomainEvent> LoadRecent(int limit)
        {
            var result = new List<DomainEvent>();
            if (limit <= 0) return result;

            lock (Sync)
            {
                if (!File.Exists(_filePath)) return result;
                foreach (string line in File.ReadAllLines(_filePath).Skip(1).Reverse())
                {
                    if (result.Count >= limit) break;
                    string[] fields = ParseCsvLine(line);
                    if (fields.Length != 4 && fields.Length != 6) continue;

                    DateTime timestamp;
                    if (!DateTime.TryParse(fields[0], CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind, out timestamp))
                        continue;

                    result.Add(new DomainEvent
                    {
                        Timestamp = timestamp,
                        DeviceIp = fields[1],
                        Domain = fields[2],
                        RecordType = fields[3],
                        DeviceMac = fields.Length == 6 ? fields[4] : String.Empty,
                        DeviceName = fields.Length == 6 ? fields[5] : String.Empty
                    });
                }
            }

            return result;
        }

        public void RemoveBefore(DateTime cutoff)
        {
            lock(Sync)
            {
                if(!File.Exists(_filePath))return;
                if(cutoff==DateTime.MaxValue){File.Delete(_filePath);return;}
                string temp=_filePath+"."+Guid.NewGuid()+".tmp";
                try
                {
                    using(var output=new StreamWriter(temp,false,new UTF8Encoding(false)))
                    {
                        bool header=true;
                        foreach(string line in File.ReadLines(_filePath))
                        {
                            if(header){output.WriteLine(line);header=false;continue;}
                            string[] fields=ParseCsvLine(line);
                            DateTime time;
                            if(fields.Length==0 || !DateTime.TryParse(fields[0],CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out time) || time>=cutoff)
                                output.WriteLine(line);
                        }
                    }
                    File.Replace(temp,_filePath,null);
                }
                finally{if(File.Exists(temp))File.Delete(temp);}
            }
        }

        private void UpgradeLegacyHeader()
        {
            if (!File.Exists(_filePath) || new FileInfo(_filePath).Length == 0) return;
            string[] lines = File.ReadAllLines(_filePath);
            if (lines.Length == 0 ||
                !String.Equals(lines[0].TrimStart('\uFEFF'), LegacyHeader, StringComparison.OrdinalIgnoreCase))
                return;

            lines[0] = CurrentHeader;
            string temporary = _filePath + ".tmp";
            File.WriteAllLines(temporary, lines, new UTF8Encoding(false));
            File.Copy(temporary, _filePath, true);
            File.Delete(temporary);
        }

        private static string Csv(string value)
        {
            return "\"" + (value ?? String.Empty).Replace("\"", "\"\"") + "\"";
        }

        private static string[] ParseCsvLine(string line)
        {
            var fields = new List<string>();
            var current = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < (line ?? String.Empty).Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else quoted = !quoted;
                }
                else if (c == ',' && !quoted)
                {
                    fields.Add(current.ToString());
                    current.Clear();
                }
                else current.Append(c);
            }
            fields.Add(current.ToString());
            return fields.ToArray();
        }
    }
}

