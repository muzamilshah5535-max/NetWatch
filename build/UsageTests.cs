using System;
using System.Linq;
using NetWatch;
class UsageTests
{
    static void Main()
    {
        var t=new DateTime(2026,12,31,23,59,50);
        const string id="MAC:112233445566";
        var v=Usage.Between(id,t,t.AddSeconds(20),100,50,300,50,30).ToList();
        if(v.Count!=2 || v[0].Down!=1500 || v[1].Down!=2500 || v.Sum(x=>x.Up)!=1000
            || v[1].Hour.Year!=2027 || Usage.Read(v[0].Serialize()).Down!=1500
            || Usage.Read("oops")!=null || Usage.Between(id,t,t,1,2,3,4,30).Any()
            || Usage.Between(id,t,t.AddSeconds(60),1,2,3,4,30).Any()
            || Usage.Between(id,t,t.AddSeconds(10),1,null,3,4,30).Any()
            || Usage.Between("IP:1",t,t.AddSeconds(10),1,2,3,4,30).Any())
            throw new Exception("Usage regression");
        Console.WriteLine("Usage interval, rollover, persistence and gap tests passed.");
    }
}
