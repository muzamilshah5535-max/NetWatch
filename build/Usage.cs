using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NetWatch
{
    // Integrate adjacent observations only. Never bridge a restart, offline device or missing counter.
    public sealed class Usage
    {
        public string Identity { get; set; }
        public DateTime Hour { get; set; }
        public double Down { get; set; }
        public double Up { get; set; }
        public double Seconds { get; set; }

        public static IEnumerable<Usage> Between(string id, DateTime start, DateTime end,
            long? down0, long? up0, long? down1, long? up1, int maxSeconds)
        {
            double span = (end-start).TotalSeconds;
            if (span <= 0 || span > maxSeconds || !id.StartsWith("MAC:",StringComparison.Ordinal)
                || new[]{down0,up0,down1,up1}.Any(x=>!x.HasValue || x.Value<0)) yield break;
            for (DateTime t=start;t<end;)
            {
                DateTime hour=t.Date.AddHours(t.Hour);
                DateTime next=hour.AddHours(1)<end ? hour.AddHours(1) : end;
                double seconds=(next-t).TotalSeconds;
                double mid=((t-start).TotalSeconds+seconds/2)/span;
                yield return new Usage { Identity=id, Hour=hour, Seconds=seconds,
                    Down=seconds*((1-mid)*down0.Value+mid*down1.Value),
                    Up=seconds*((1-mid)*up0.Value+mid*up1.Value) };
                t=next;
            }
        }

        public string Serialize()
        {
            return String.Format(CultureInfo.InvariantCulture,"{0}|{1}|{2:R}|{3:R}|{4:R}",Identity,Hour.Ticks,Down,Up,Seconds);
        }
        public static Usage Read(string line)
        {
            string[] p=line.Split('|');
            long ticks;
            double d,u,s;
            if(p.Length!=5 || !long.TryParse(p[1],out ticks) || ticks<0 || ticks>DateTime.MaxValue.Ticks
                || !Number(p[2],out d) || !Number(p[3],out u) || !Number(p[4],out s)) return null;
            return new Usage{Identity=p[0],Hour=new DateTime(ticks),Down=d,Up=u,Seconds=s};
        }
        static bool Number(string text,out double n)
        {
            return Double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out n) && n>=0 && !Double.IsInfinity(n);
        }
    }
}
