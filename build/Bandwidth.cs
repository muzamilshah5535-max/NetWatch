using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace NetWatch
{
    public partial class MainWindow
    {
        readonly TextBlock rateReport=LabelText("Connect in Routers to inspect the next device list.",14);
        readonly DispatcherTimer meterTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        readonly ComboBox meterPicker=new ComboBox{MinWidth=200,MaxWidth=350,Margin=new Thickness(4),VerticalContentAlignment=VerticalAlignment.Center};
        readonly StackPanel meterBody=new StackPanel();
        readonly Queue<double[]> meterPlot=new Queue<double[]>();
        readonly System.Diagnostics.Stopwatch elapsed=System.Diagnostics.Stopwatch.StartNew();
        List<NetworkInterface> available=new List<NetworkInterface>();
        long lastDown,lastUp,totalDown,totalUp;
        double lastTick=-1;
        string selectedAdapter;
        bool readingAdapters;

        internal static double[] RateDelta(long down0,long up0,long down1,long up1,double seconds)
        {
            if(seconds<=0 || seconds>8 || down0<0 || up0<0 || down1<down0 || up1<up0)return null;
            return new[]{(down1-down0)/seconds,(up1-up0)/seconds};
        }

        void InitBandwidth()
        {
            var panel=new StackPanel();
            var tab=Page("Bandwidth",panel);
            panel.Children.Add(LabelText("Bandwidth",25));
            panel.Children.Add(LabelText("This PC only   /   Includes local transfers and internet traffic. Choose one adapter to avoid counting VPN traffic twice."));
            panel.Children.Add(Row(meterPicker,ActionButton("Refresh adapters",ListAdapters),ActionButton("Reset session",ResetMeter)));
            panel.Children.Add(meterBody);
            panel.Children.Add(LabelText("Router rate diagnostics",18));
            panel.Children.Add(rateReport);
            panel.Children.Add(Row(ActionButton("Copy summary",()=>Clipboard.SetText(rateReport.Text)),ActionButton("Routers",()=>Navigate("Routers"))));
            panel.Children.Add(LabelText("Summary includes counts and field formats only. A missing rate is unknown. A reported zero may mean idle traffic or a firmware placeholder."));
            meterTimer.Tick+=(s,e)=>ReadMeter();
            meterPicker.SelectionChanged+=(s,e)=>{if(!readingAdapters)ResetMeter();};
            WorkspaceTabs.SelectionChanged+=(s,e)=>{
                if(e.OriginalSource!=WorkspaceTabs)return;
                if(tab.IsSelected && IsLoaded){ListAdapters();meterTimer.Start();}
                else{meterTimer.Stop();lastTick=-1;}
            };
            Closed+=(s,e)=>meterTimer.Stop();
        }

        void ListAdapters()
        {
            readingAdapters=true;
            try{
                available=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up &&
                    n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).OrderByDescending(n=>n.GetIPProperties().GatewayAddresses.Count>0).ToList();
                meterPicker.ItemsSource=available.Select(n=>n.Name).ToList();
                int match=available.FindIndex(n=>n.Id==selectedAdapter);
                meterPicker.SelectedIndex=available.Count==0?-1:Math.Max(0,match);
            }catch(NetworkInformationException){available.Clear();meterPicker.ItemsSource=null;}
            finally{readingAdapters=false;}
            ResetMeter();
        }

        void ResetMeter()
        {
            lastTick=-1;totalDown=totalUp=0;meterPlot.Clear();
            ReadMeter();
        }

        void ReadMeter()
        {
            meterBody.Children.Clear();
            try{
                int index=meterPicker.SelectedIndex;
                if(index<0 || index>=available.Count){meterBody.Children.Add(LabelText("No active adapter. Connect and refresh adapters."));return;}
                selectedAdapter=available[index].Id;
                var nic=NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n=>n.Id==selectedAdapter && n.OperationalStatus==OperationalStatus.Up);
                if(nic==null){lastTick=-1;meterBody.Children.Add(LabelText("Adapter disconnected. Refresh adapters."));return;}
                var counters=nic.GetIPStatistics();
                long down=counters.BytesReceived,up=counters.BytesSent;
                double now=elapsed.Elapsed.TotalSeconds;
                double[] sample=lastTick<0?null:RateDelta(lastDown,lastUp,down,up,now-lastTick);
                if(sample!=null){totalDown+=down-lastDown;totalUp+=up-lastUp;}
                lastDown=down;lastUp=up;lastTick=now;
                meterPlot.Enqueue(sample);if(meterPlot.Count>60)meterPlot.Dequeue();
                if(sample==null){meterBody.Children.Add(LabelText("Taking a fresh reading…"));return;}
                var cards=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
                cards.Children.Add(Card("↓  DOWNLOAD",Speed(sample[0]),Teal));
                cards.Children.Add(Card("↑  UPLOAD",Speed(sample[1]),Blue));
                meterBody.Children.Add(cards);
                meterBody.Children.Add(LabelText("Session received   "+Bytes(totalDown)+"      •      Sent   "+Bytes(totalUp)+"      •      Updated "+DateTime.Now.ToLongTimeString()));
                meterBody.Children.Add(Chart(meterPlot));
                meterBody.Children.Add(LabelText("Turquoise ↓   /   Blue ↑     •     Last 60 readings. Leaving this page ends the session.",12));
            }catch(NetworkInformationException){lastTick=-1;meterBody.Children.Add(LabelText("Counters unavailable. Select another adapter."));}
            catch(NotSupportedException){lastTick=-1;meterBody.Children.Add(LabelText("This adapter does not expose Windows counters."));}
            finally{Localize(meterBody);}
        }

        void DescribeRates(IList<HuaweiRouterDevice> devices)
        {
            var active=devices.Where(d=>d.Status=="Online").ToList();
            rateReport.Text="Last successful sync   "+DateTime.Now.ToString("G")+"   •   "+devices.Count+" devices   •   "+active.Count+" online"+
                Environment.NewLine+String.Join(Environment.NewLine,active.GroupBy(d=>d.RateFormat).Select(g=>g.Key+"   ×   "+g.Count()));
        }
    }
}
