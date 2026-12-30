using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Text;
using Microsoft.Win32;

namespace NetWatch
{
    public partial class MainWindow
    {
        static readonly string OpsDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NetWatch");
        static readonly Brush Ink=new SolidColorBrush(Color.FromRgb(21,37,63));
        static readonly Brush Teal=new SolidColorBrush(Color.FromRgb(0,126,127));
        static readonly Brush Blue=new SolidColorBrush(Color.FromRgb(37,99,235));
        readonly Dictionary<string,string[]> labels=new Dictionary<string,string[]>();
        readonly Dictionary<string,string> states=new Dictionary<string,string>();
        readonly Dictionary<string,Usage> totals=new Dictionary<string,Usage>();
        readonly List<string> journal=new List<string>();
        readonly Queue<double[]> graph=new Queue<double[]>();
        readonly StackPanel dashboard=new StackPanel(), usagePage=new StackPanel(), healthPage=new StackPanel(),
            logPage=new StackPanel(), topology=new StackPanel(), profile=new StackPanel();
        readonly TextBlock opsNotice=LabelText("",13);
        readonly TextBlock health=LabelText("No checks yet",15);
        readonly DatePicker since=new DatePicker{SelectedDate=DateTime.Today};
        readonly DatePicker until=new DatePicker{SelectedDate=DateTime.Today};
        readonly ComboBox period=new ComboBox{MinWidth=135,Margin=new Thickness(4)};
        readonly DataGrid usageGrid=Table(290);
        readonly DataGrid inventory=Table(305);
        readonly TextBlock emptyInventory=LabelText("",14);
        readonly TextBlock resultsLabel=LabelText("",13);
        readonly TextBox searchDevices=new TextBox{MinWidth=210,Padding=new Thickness(7),Margin=new Thickness(4)};
        readonly StackPanel chartPanel=new StackPanel();
        readonly TextBlock usageTotal=LabelText("",16);
        readonly ListBox logView=new ListBox{Height=360};
        readonly DispatcherTimer healthTimer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};
        TabItem profileTab;
        DateTime lastSync;
        bool routerRefreshFailed;
        bool checking;
        string healthSummary="Run a check in Network health";
        string lastHealth;
        static string KeyOf(DevicePresenceRecord d){return NetworkAnalytics.GetDeviceIdentityKey(d.MacAddress,d.IpAddress);}
        string Display(DevicePresenceRecord d)
        {
            string[] a;
            return labels.TryGetValue(KeyOf(d),out a) && a[0].Length>0?a[0]:d.DeviceName;
        }
        static TextBlock LabelText(string text,int size=14,Brush brush=null)
        {
            return new TextBlock{Text=text,FontSize=size,Foreground=brush??Ink,TextWrapping=TextWrapping.Wrap,
                Margin=new Thickness(5,5,5,7),FontWeight=size>=16?FontWeights.SemiBold:FontWeights.Normal};
        }
        static DataGrid Table(int height)
        {
            return new DataGrid{Height=height,IsReadOnly=true,AutoGenerateColumns=true,CanUserAddRows=false,
                Background=Brushes.White,BorderThickness=new Thickness(0),RowHeight=31,ColumnHeaderHeight=34,
                AlternatingRowBackground=Brushes.AliceBlue,HorizontalGridLinesBrush=Brushes.WhiteSmoke};
        }
        static WrapPanel Row(params UIElement[] elements)
        {
            var p=new WrapPanel{Margin=new Thickness(0,4,0,6)};
            foreach(var child in elements)p.Children.Add(child);
            return p;
        }
        static Button ActionButton(string text,Action action)
        {
            var button=new Button{Content=text,Background=Blue,Foreground=Brushes.White,BorderThickness=new Thickness(0)};
            button.IsEnabledChanged+=(s,e)=>button.Opacity=button.IsEnabled?1:.5;
            button.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"NetWatch");}};
            return button;
        }
        static Border Card(string title,string value,Brush color)
        {
            var layout=new DockPanel{LastChildFill=true};
            string glyph=title=="Inventory"?"\uE772":title=="Named devices"?"\uE77B":title=="With MAC"?"\uE968":
                title=="ONLINE"?"\uE73E":title=="OFFLINE"?"\uE711":title.StartsWith("↓")?"\uE896":"\uE898";
            var icon=new Border{Tag="metric-icon",CornerRadius=new CornerRadius(12),Height=40,Width=40,
                Background=Paint(22,44,70),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,4,0),
                Child=new TextBlock{Tag="metric-glyph",Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),
                    FontSize=18,Foreground=Paint(250,210,124),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
            DockPanel.SetDock(icon,Dock.Right);layout.Children.Add(icon);
            var stack=new StackPanel();
            var caption=LabelText(title,13);caption.Tag="caption";stack.Children.Add(caption);
            var number=LabelText(value,value.Length>8?19:28);number.Margin=new Thickness(5,0,0,3);stack.Children.Add(number);
            layout.Children.Add(stack);
            return new Border{Child=layout,Background=Brushes.White,Padding=new Thickness(13,10,13,10),CornerRadius=new CornerRadius(12),
                Margin=new Thickness(4,5,4,9),BorderThickness=new Thickness(3,0,0,0),BorderBrush=color};
        }
        TabItem Page(string title,StackPanel p)
        {
            p.Margin=new Thickness(16);
            var item=new TabItem{Header=title,Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
            WorkspaceTabs.Items.Add(item);
            return item;
        }
        void InitializeOperations()
        {
            if(profileTab!=null)return;
            Width=Math.Min(1260,SystemParameters.WorkArea.Width);
            Height=Math.Min(810,SystemParameters.WorkArea.Height);
            Title="NetWatch 0.6.6  •  Network operations";
            try
            {
                Directory.CreateDirectory(OpsDir);
                foreach(string line in Lines("profiles.tsv"))
                {
                    var f=line.Split('\t');
                    if(f.Length==5)labels[f[0]]=f.Skip(1).ToArray();
                }
                journal.AddRange(Lines("activity.log").Take(1000));
                foreach(var item in Lines("usage.dat").Select(Usage.Read).Where(x=>x!=null)) AddUsage(item);
            }
            catch(Exception ex){opsNotice.Text=ex.Message;}
            foreach(var d in _devicePresence.Items)states[KeyOf(d)]=d.Status;
            var home=Page("Dashboard",dashboard);
            WorkspaceTabs.Items.Remove(home);
            WorkspaceTabs.Items.Insert(0,home);
            WorkspaceTabs.SelectedItem=home;
            profileTab=Page("Device profile",profile);
            profile.Children.Add(LabelText("Double-click a device in Dashboard or Routers to open its profile.",16));
            Page("Data usage",usagePage);
            Page("Network health",healthPage);
            Page("Topology",topology);
            Page("Alerts & reports",logPage);
            inventory.MouseDoubleClick+=(s,e)=>{
                var row=inventory.SelectedItem as InventoryRow;
                if(row!=null)OpenProfile(row.Record);
            };
            inventory.SelectionMode=DataGridSelectionMode.Single;
            inventory.AutoGeneratingColumn+=(s,e)=>{
                if(e.PropertyName=="Record"){e.Cancel=true;return;}
                if(lastSync==default(DateTime) && (e.PropertyName=="Router" || e.PropertyName=="LAN" || e.PropertyName=="Link")){e.Cancel=true;return;}
                e.Column.Header=T(e.PropertyName=="LastSeen"?"Last seen":e.PropertyName);
                if(e.PropertyName=="IP")e.Column.MinWidth=136;
                if(e.PropertyName=="MAC")e.Column.MinWidth=168;
                if(e.PropertyName=="Group")e.Column.MinWidth=85;
                if(e.PropertyName=="LastSeen")e.Column.MinWidth=140;
                if(e.PropertyName=="Device"){
                    e.Column.MinWidth=140;
                    e.Column.Width=new DataGridLength(1,DataGridLengthUnitType.Star);
                }
                if(e.Column is DataGridTextColumn){
                    var style=new Style(typeof(TextBlock));
                    style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center));
                    style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
                    if(e.PropertyName=="Device")style.Setters.Add(new Setter(TextBlock.FontWeightProperty,FontWeights.SemiBold));
                    if(e.PropertyName=="IP" || e.PropertyName=="MAC")style.Setters.Add(new Setter(TextBlock.FontFamilyProperty,new FontFamily("Cascadia Mono, Consolas")));
                    ((DataGridTextColumn)e.Column).ElementStyle=style;
                }
            };
            RouterDevicesGrid.MouseDoubleClick+=(s,e)=>OpenProfile(RouterDevicesGrid.SelectedItem as DevicePresenceRecord);
            searchDevices.TextChanged+=(s,e)=>FillInventory();
            var heading=new DockPanel();
            var refresh=ActionButton("Refresh devices",RefreshDevices);
            refresh.Background=Paint(243,201,116);refresh.Foreground=Ink;refresh.FontWeight=FontWeights.SemiBold;
            DockPanel.SetDock(refresh,Dock.Right);heading.Children.Add(refresh);
            heading.Children.Add(LabelText("Network overview",26));
            dashboard.Children.Add(heading);
            opsNotice.Margin=new Thickness(4,0,4,0);
            dashboard.Children.Add(opsNotice);
            dashboard.Children.Add(chartPanel);
            searchDevices.ToolTip="Ctrl+F";
            PreviewKeyDown+=(sender,key)=>{
                if(key.Key==System.Windows.Input.Key.F && System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control){
                    Navigate("Dashboard");Dispatcher.BeginInvoke(new Action(()=>{searchDevices.Focus();searchDevices.SelectAll();}));key.Handled=true;
                }
            };
            searchDevices.VerticalContentAlignment=VerticalAlignment.Center;
            var open=ActionButton("Open profile",()=>{
                var row=inventory.SelectedItem as InventoryRow;
                if(row!=null)OpenProfile(row.Record);else inventory.Focus();
            });
            open.Visibility=Visibility.Collapsed;
            open.ToolTip="Double-click a device or select a row to inspect it.";
            inventory.SelectionChanged+=(sender,args)=>open.Visibility=inventory.SelectedItem!=null?Visibility.Visible:Visibility.Collapsed;
            dashboard.Children.Add(Row(LabelText("Find a device"),searchDevices,ActionButton("Routers",()=>Navigate("Routers")),ActionButton("Bandwidth",()=>Navigate("Bandwidth")),open));
            dashboard.Children.Add(resultsLabel);
            dashboard.Children.Add(emptyInventory);
            dashboard.Children.Add(inventory);
            usagePage.Children.Add(LabelText("Data usage",25));
            usagePage.Children.Add(LabelText("Estimates from consecutive router rates during automatic refresh. Gaps, offline devices and missing rates are excluded. Coverage is observed device time. No ISP billing totals."));
            foreach(var label in new[]{"Today","Last 7 days","This month","Last 30 days","Custom"})period.Items.Add(label);
            period.SelectedIndex=0;
            usagePage.Children.Add(Row(period,since,until,ActionButton("Apply",RefreshUsage),ActionButton("Export CSV",ExportUsage)));
            period.SelectionChanged+=(s,e)=>{
                int i=period.SelectedIndex;
                if(i==4)return;
                since.SelectedDate=i==2?new DateTime(DateTime.Today.Year,DateTime.Today.Month,1):DateTime.Today.AddDays(i==1?-6:i==3?-29:0);
                until.SelectedDate=DateTime.Today;
                RefreshUsage();
            };
            usagePage.Children.Add(usageTotal);
            usagePage.Children.Add(usageGrid);
            logPage.Children.Add(LabelText("Activity & reports",25));
            logPage.Children.Add(LabelText("Last 1,000 local events. Changes are recorded after successful router syncs."));
            logPage.Children.Add(Row(ActionButton("Export events",()=>Export("events",new[]{new[]{"Event"}}.Concat(journal.Select(x=>new[]{x})))),
                ActionButton("Inventory CSV",ExportInventory),ActionButton("Print / PDF",PrintReport)));
            logPage.Children.Add(logView);
            InitPrivacy();
            InitBandwidth();
            InitApps();
            InitHealth();
            RefreshOperations();
            SetupWorkspace();
            Closed+=(s,e)=>healthTimer.Stop();
        }
        void Navigate(string title)
        {
            foreach(TabItem item in WorkspaceTabs.Items)if(Convert.ToString(item.Tag??item.Header)==title)WorkspaceTabs.SelectedItem=item;
        }
        static IEnumerable<string> Lines(string name)
        {
            var path=Path.Combine(OpsDir,name);
            return File.Exists(path)?File.ReadLines(path):Enumerable.Empty<string>();
        }
        void SaveLines(string name,IEnumerable<string> lines)
        {
            try{
                string path=Path.Combine(OpsDir,name),temp=path+"."+Guid.NewGuid()+".tmp";
                File.WriteAllLines(temp,lines);
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }catch(Exception ex){opsNotice.Text="Could not save "+name+" • "+ex.Message;}
        }
        static string Clean(string s){return (s??"").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ').Trim();}
        void Note(string message)
        {
            journal.Insert(0,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"   "+Clean(message));
            if(journal.Count>1000)journal.RemoveAt(1000);
            logView.ItemsSource=journal.ToArray();
            SaveLines("activity.log",journal);
        }
        void AddUsage(Usage v)
        {
            string key=v.Identity+"|"+v.Hour.Ticks;
            Usage old;
            if(!totals.TryGetValue(key,out old))totals[key]=v;
            else{old.Down+=v.Down;old.Up+=v.Up;old.Seconds+=v.Seconds;}
        }
        class Rate { public long? Down,Up; }
        Dictionary<string,Rate> previousRates=new Dictionary<string,Rate>();
        HashSet<string> conflicts=new HashSet<string>();
        void OperationsSnapshot()
        {
            var now=DateTime.Now;
            var current=new Dictionary<string,Rate>();
            bool auto=RouterAutoRefreshCheckBox.IsChecked==true;
            int gap=(int)_routerAutoRefreshTimer.Interval.TotalSeconds+8;
            foreach(var d in _devicePresence.Items)
            {
                string id=KeyOf(d),old;
                if(!states.TryGetValue(id,out old))Note("New device • "+Display(d)+" • "+d.MacAddress+" • "+d.Status);
                else if(old!=d.Status && old!="Not checked")Note(Display(d)+" • "+d.MacAddress+" • "+old+" → "+d.Status);
                states[id]=d.Status;
                d.LanCheck="Unchecked";
                if(d.Status!="Online" || !d.TrafficReceiveRateBytesPerSecond.HasValue || !d.TrafficSendRateBytesPerSecond.HasValue)continue;
                Rate before;
                var rate=new Rate{Down=d.TrafficReceiveRateBytesPerSecond,Up=d.TrafficSendRateBytesPerSecond};
                current[id]=rate;
                if(auto && previousRates.TryGetValue(id,out before))
                    foreach(var v in Usage.Between(id,lastSync,now,before.Down,before.Up,rate.Down,rate.Up,gap))AddUsage(v);
            }
            previousRates=auto?current:new Dictionary<string,Rate>();
            if(lastSync==default(DateTime)){
                inventory.ItemsSource=null;
                inventory.Columns.Clear();
            }
            routerRefreshFailed=false;
            lastSync=now;
            foreach(var group in _devicePresence.Items.Where(d=>d.Status=="Online" && !String.IsNullOrWhiteSpace(d.IpAddress)).GroupBy(d=>d.IpAddress))
                if(group.Select(d=>d.MacAddress).Distinct().Count()>1 && !conflicts.Contains(group.Key))Note("Possible IP conflict • "+group.Key);
            conflicts=new HashSet<string>(_devicePresence.Items.Where(d=>d.Status=="Online").GroupBy(d=>d.IpAddress)
                .Where(g=>g.Select(d=>d.MacAddress).Distinct().Count()>1).Select(g=>g.Key));
            if(auto)SaveLines("usage.dat",totals.Values.Select(v=>v.Serialize()));
            graph.Enqueue(current.Count==0?null:new[]{current.Values.Sum(r=>(double)r.Down.Value),current.Values.Sum(r=>(double)r.Up.Value)});
            if(graph.Count>60)graph.Dequeue();
            RefreshOperations();
        }
        static string Speed(double value){return (value*8/1000000).ToString("N2")+" Mbps";}
        static string Bytes(double value){return value>=1e9?(value/1e9).ToString("N3")+" GB":(value/1e6).ToString("N2")+" MB";}
        static FrameworkElement Chart(IEnumerable<double[]> samples)
        {
            var canvas=new Canvas{Width=800,Height=110,Background=Ink};
            var data=samples.ToList();
            double max=Math.Max(1,data.Where(a=>a!=null).SelectMany(a=>a).DefaultIfEmpty().Max());
            for(int i=1;i<=3;i++)canvas.Children.Add(new System.Windows.Shapes.Line{X1=0,X2=800,Y1=i*27,Y2=i*27,Stroke=Brushes.SlateGray,Opacity=.28});
            for(int c=0;c<2;c++)
            {
                Point? last=null;
                for(int i=0;i<data.Count;i++)
                {
                    if(data[i]==null){last=null;continue;}
                    var point=new Point(6+788.0*i/Math.Max(1,data.Count-1),101-data[i][c]*90/max);
                    var start=last??new Point(point.X-1,point.Y);
                    canvas.Children.Add(new System.Windows.Shapes.Line{X1=start.X,Y1=start.Y,X2=point.X,Y2=point.Y,Stroke=c==0?Brushes.Turquoise:Brushes.CornflowerBlue,StrokeThickness=2.8});
                    last=point;
                }
            }
            return new Viewbox{Child=canvas,Stretch=Stretch.Fill,Height=110,Margin=new Thickness(4)};
        }
        class InventoryRow
        {
            public DevicePresenceRecord Record{get;set;}
            public string Device{get;set;} public string Router{get;set;} public string LAN{get;set;}
            public string IP{get;set;} public string MAC{get;set;} public string Group{get;set;}
            public string Link{get;set;} public string LastSeen{get;set;}
        }
        void FillInventory()
        {
            string q=searchDevices.Text.Trim();
            var previous=inventory.SelectedItem as InventoryRow;
            var all=Combined();
            var visible=all.Select(d=>new InventoryRow{Record=d,Device=Display(d),Router=d.Status,LAN=d.LanCheck,
                IP=d.IpAddress,MAC=d.MacAddress,Group=Metadata(d)[1],Link=d.PortType,LastSeen=d.LastSeenText})
                .Where(r=>String.Join(" ",r.Device,r.IP,r.MAC,r.Group,r.Router,r.Record.DeviceName).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)
                .OrderByDescending(r=>r.Router=="Online").ThenBy(r=>r.Device).ToList();
            inventory.ItemsSource=visible;
            if(previous!=null)inventory.SelectedItem=visible.FirstOrDefault(r=>KeyOf(r.Record)==KeyOf(previous.Record));
            inventory.Visibility=visible.Count==0?Visibility.Collapsed:Visibility.Visible;
            emptyInventory.Visibility=visible.Count==0?Visibility.Visible:Visibility.Collapsed;
            emptyInventory.Text=T(all.Count==0?"No devices yet. Refresh the local inventory or connect a router.":"No matches. Try another name, IP or MAC.");
            resultsLabel.Text=T("Devices")+"     "+visible.Count+" / "+all.Count+(visible.Count>0?"      ·      "+T("Double-click a row for details"):"");
            inventory.Height=Math.Max(110,Math.Min(ActualHeight-370,38+36*visible.Count+18));
            if(Double.IsNaN(inventory.Height))inventory.Height=300;
        }
        void RefreshOperations()
        {
            FillInventory();
            chartPanel.Children.Clear();
            var cards=new System.Windows.Controls.Primitives.UniformGrid{Columns=4};
            var latest=routerRefreshFailed?null:graph.LastOrDefault();
            if(lastSync==default(DateTime)){
                var local=Combined();
                cards.Columns=3;
                cards.Children.Add(Card("Inventory",local.Count.ToString(),Blue));
                cards.Children.Add(Card("Named devices",local.Count(d=>!String.IsNullOrWhiteSpace(d.DeviceName) && !d.DeviceName.StartsWith("Unknown",StringComparison.OrdinalIgnoreCase) && d.DeviceName!=d.IpAddress).ToString(),Teal));
                cards.Children.Add(Card("With MAC",local.Count(d=>KeyOf(d).StartsWith("MAC:")).ToString(),Paint(200,150,58)));
            }else{
            cards.Children.Add(Card("ONLINE",lastSync==default(DateTime)?"—":_devicePresence.OnlineCount.ToString(),Teal));
            cards.Children.Add(Card("OFFLINE",lastSync==default(DateTime)?"—":_devicePresence.OfflineCount.ToString(),Brushes.IndianRed));
            cards.Children.Add(Card("↓  DOWNLOAD",latest==null?"—":Speed(latest[0]),Teal));
            cards.Children.Add(Card("↑  UPLOAD",latest==null?"—":Speed(latest[1]),Blue));
            }
            chartPanel.Children.Add(cards);
            chartPanel.Children.Add(LabelText(lastSync==default(DateTime)?"Local observations only. Connect a router to verify status and rates.":
                (routerRefreshFailed?"Refresh failed • Last successful sync ":"Snapshot ")+lastSync.ToString("G")+
                "   •   Unverified router records "+_devicePresence.OtherCount+"   •   Local only "+(Combined().Count-_devicePresence.Items.Count)+
                (latest==null?"":"   •   Rates from reporting devices only"),13));
            if(lastSync!=default(DateTime) && latest==null)
                chartPanel.Children.Add(LabelText(RateNotice(),13));
            if(graph.Any(x=>x!=null)){
                chartPanel.Children.Add(LabelText("↓ Download  ·  turquoise       ↑ Upload  ·  blue       /       "+graph.Count+" samples",12));
                chartPanel.Children.Add(Chart(graph));
            }
            if(lastHealth!=null)chartPanel.Children.Add(LabelText(healthSummary,13,Teal));
            var today=totals.Values.Where(v=>v.Hour.Date==DateTime.Today).ToList();
            if(today.Count>0)
            {
                var top=today.GroupBy(v=>v.Identity).OrderByDescending(g=>g.Sum(v=>v.Down+v.Up)).Take(3).Select(g=>{
                    var device=_devicePresence.Items.FirstOrDefault(d=>KeyOf(d)==g.Key);
                    return (device==null?g.Key:Display(device))+"  "+Bytes(g.Sum(v=>v.Down+v.Up));
                });
                chartPanel.Children.Add(LabelText("Today, estimated   "+Bytes(today.Sum(v=>v.Down+v.Up))+"     •     Top devices    "+String.Join("    /    ",top),13));
            }
            if(journal.Count>0)chartPanel.Children.Add(LabelText(journal[0],12));
            logView.ItemsSource=journal.ToArray();
            topology.Children.Clear();
            topology.Children.Add(LabelText("Router connections",25));
            topology.Children.Add(LabelText("Logical groups by reported medium • physical hops unknown"));
            topology.Children.Add(Card("GATEWAY",RouterHostBox.Text,Blue));
            foreach(var g in Combined().Where(d=>d.Status=="Online" || d.Status=="Unknown").GroupBy(d=>d.Status=="Online"?d.PortType:"LAN • unverified"))
            {
                topology.Children.Add(LabelText("↳   "+(String.IsNullOrWhiteSpace(g.Key)?"Unspecified":g.Key)+"   /   "+g.Count(),16));
                topology.Children.Add(Row(g.Select(d=>(UIElement)ActionButton(Display(d)+"   "+d.IpAddress,()=>OpenProfile(d))).ToArray()));
            }
            RefreshUsage();
            Localize(chartPanel);
            Localize(topology);
            Localize(usagePage);
        }
        class UsageRow
        {
            public string Device{get;set;} public string Identity{get;set;}
            public string Download{get;set;} public string Upload{get;set;}
            public string Total{get;set;} public string Coverage{get;set;}
        }
        List<UsageRow> usageRows=new List<UsageRow>();
        string RateNotice(){
            if(routerRefreshFailed)return "Showing saved data. Check Routers and retry the refresh.";
            if(lastSync==default(DateTime))return "Connect in Routers to check whether per-device rates are available.";
            if(_devicePresence.OnlineCount==0)return "No router-confirmed online devices in this snapshot.";
            return "No complete upload and download rates for online devices in this snapshot. Open Bandwidth for details and this PC’s live rates.";
        }
        void RefreshUsage()
        {
            usageRows.Clear();
            usageGrid.ItemsSource=null;
            if(!since.SelectedDate.HasValue || !until.SelectedDate.HasValue || since.SelectedDate>until.SelectedDate)
            {usageTotal.Text="Choose a valid date range.";return;}
            var rows=totals.Values.Where(v=>v.Hour.Date>=since.SelectedDate.Value && v.Hour.Date<=until.SelectedDate.Value).ToList();
            foreach(var g in rows.GroupBy(x=>x.Identity).OrderByDescending(g=>g.Sum(x=>x.Down+x.Up)))
            {
                var d=_devicePresence.Items.FirstOrDefault(x=>KeyOf(x)==g.Key);
                usageRows.Add(new UsageRow{Device=d==null?"Historical device":Display(d),Identity=g.Key,
                    Download=Bytes(g.Sum(x=>x.Down)),Upload=Bytes(g.Sum(x=>x.Up)),Total=Bytes(g.Sum(x=>x.Down+x.Up)),
                    Coverage=TimeSpan.FromSeconds(g.Sum(x=>x.Seconds)).ToString(@"d\.hh\:mm\:ss")});
            }
            usageGrid.ItemsSource=usageRows;
            usageTotal.Text=rows.Count==0?(routerRefreshFailed || graph.LastOrDefault()==null ? RateNotice() :
                RouterAutoRefreshCheckBox.IsChecked!=true ? "Enable auto-refresh in Routers to collect usage intervals." :
                "No usage in this date range. Each device needs two consecutive rate samples with a valid MAC.") :
                "Estimated total   "+Bytes(rows.Sum(x=>x.Down+x.Up))+"     /     "+usageRows.Count+" devices";
        }
        string[] Metadata(DevicePresenceRecord d)
        {
            string[] result;
            return labels.TryGetValue(KeyOf(d),out result)?result:new[]{"","","",""};
        }
        void OpenProfile(DevicePresenceRecord d)
        {
            if(d==null)return;
            WorkspaceTabs.SelectedItem=profileTab;
            string id=KeyOf(d);
            profile.Children.Clear();
            Dispatcher.BeginInvoke(new Action(()=>Localize(profile)));
            profile.Children.Add(LabelText(Display(d),25));
            profile.Children.Add(LabelText(d.IpAddress+"     •     "+d.MacAddress+"     •     "+d.PortType+"     •     "+d.DeviceTypeDisplay));
            profile.Children.Add(LabelText("Router  "+d.Status+"     /     Last seen  "+d.LastSeenText+"     /     Duration  "+d.ConnectionDuration));
            var probe=LabelText("LAN  "+d.LanCheck+"     /     Device internet  Unknown");
            profile.Children.Add(probe);
            var probeButton=new Button{Content="Check LAN response",IsEnabled=d.Status=="Online"};
            probeButton.Click+=async(s,e)=>{
                var ip=d.IpAddress;
                var sync=lastSync;
                if(!PrivateIp(ip)){probe.Text="Requires a current private IPv4 address.";return;}
                probeButton.IsEnabled=false;
                string response=await Task.Run(()=>PingOne(ip));
                if(lastSync==sync && d.IpAddress==ip)
                {
                    d.LanCheck=response;
                    RouterDevicesGrid.Items.Refresh();FillInventory();
                    probe.Text="LAN  "+response+"     /     Device internet  Unknown";
                }
                else probe.Text="Router data changed. Reopen this profile.";
                probeButton.IsEnabled=true;
            };
            profile.Children.Add(Row(probeButton,ActionButton("Refresh profile",()=>OpenProfile(d)),ActionButton("Open router admin",()=>{
                var host=RouterHostBox.Text.Trim();
                if(!PrivateIp(host))throw new InvalidOperationException("Choose a private IPv4 router address.");
                if(MessageBox.Show("Open "+host+" in your browser? Review access rules there for "+d.MacAddress+". NetWatch cannot apply or verify them.","Router administration",MessageBoxButton.OKCancel)==MessageBoxResult.OK)
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo((HuaweiUseHttpsCheckBox.IsChecked==true?"https://":"http://")+IPAddress.Parse(host)+"/"){UseShellExecute=true});
            })));
            if(!id.StartsWith("MAC:")){profile.Children.Add(LabelText("No stable MAC identity. History and annotations are unavailable."));return;}
            var fields=Metadata(d).Select(v=>new TextBox{Text=v,Width=160,Padding=new Thickness(6),Margin=new Thickness(3),MaxLength=200}).ToArray();
            var editors=new WrapPanel();
            string[] names={"Alias","Group","Vendor","Notes"};
            for(int i=0;i<4;i++){var p=new StackPanel();p.Children.Add(LabelText(names[i],12));p.Children.Add(fields[i]);editors.Children.Add(p);}
            editors.Children.Add(ActionButton("Save",()=>{
                labels[id]=fields.Select(x=>Clean(x.Text)).ToArray();
                SaveLines("profiles.tsv",labels.Select(x=>x.Key+"\t"+String.Join("\t",x.Value)));
                RefreshOperations();OpenProfile(d);
            }));
            profile.Children.Add(editors);
            var samples=_trafficSamples.Where(x=>NetworkAnalytics.GetDeviceIdentityKey(x.MacAddress,x.DeviceIp)==id).Take(60).Reverse().ToList();
            profile.Children.Add(LabelText("Rate samples   /   ↓ "+d.DownloadRateText+"     ↑ "+d.UploadRateText,16));
            if(samples.Count>0)profile.Children.Add(Chart(samples.Select(x=>new[]{(double)x.DownloadBytesPerSecond,(double)x.UploadBytesPerSecond})));
            var byHour=totals.Values.Where(x=>x.Identity==id).OrderByDescending(x=>x.Hour).ToList();
            if(byHour.Count>0){
                profile.Children.Add(LabelText("Estimated hourly usage",16));
                var hours=Table(140);
                hours.ItemsSource=byHour.Select(x=>new{Hour=x.Hour.ToString("g"),Download=Bytes(x.Down),Upload=Bytes(x.Up),Seconds=(int)x.Seconds}).ToList();
                profile.Children.Add(hours);
            }
            profile.Children.Add(LabelText("Observed DNS requests   /   latest 100",16));
            var domains=Table(170);
            domains.ItemsSource=_events.Where(x=>NetworkAnalytics.GetDeviceIdentityKey(x)==id).Take(100).Select(x=>new{x.TimeText,x.Domain,x.RecordType,x.DeviceIp}).ToList();
            profile.Children.Add(domains);
            profile.Children.Add(LabelText("Connection events",16));
            foreach(string line in journal.Where(x=>!String.IsNullOrEmpty(d.MacAddress)&&x.Contains(d.MacAddress)).Take(20))profile.Children.Add(LabelText(line,12));
        }
        static bool PrivateIp(string host)
        {
            IPAddress ip;
            if(!IPAddress.TryParse(host,out ip))return false;
            var b=ip.GetAddressBytes();
            return b.Length==4 && (b[0]==10 || b[0]==192&&b[1]==168 || b[0]==172&&b[1]>=16&&b[1]<=31);
        }
        static string PingOne(string host)
        {
            try{using(var ping=new Ping()){
                var r=ping.Send(host,900);
                return r.Status==IPStatus.Success?"Reply "+r.RoundtripTime+" ms":"No reply";
            }}catch{return "Unavailable";}
        }
        DatePicker dnsStart,dnsEnd;
        void InitPrivacy()
        {
            var panel=new StackPanel();
            Page("DNS history",panel);
            panel.Children.Add(LabelText("Saved DNS history",25));
            panel.Children.Add(LabelText("Select dates to load saved requests into Domains. Current device and search filters still apply. Live requests resume when you return to a standard time range."));
            dnsStart=new DatePicker{SelectedDate=DateTime.Today.AddDays(-7)};
            dnsEnd=new DatePicker{SelectedDate=DateTime.Today};
            panel.Children.Add(Row(LabelText("From"),dnsStart,LabelText("Through"),dnsEnd,ActionButton("Load dates",()=>{
                if(!dnsStart.SelectedDate.HasValue || !dnsEnd.SelectedDate.HasValue || dnsEnd.SelectedDate<dnsStart.SelectedDate)
                    throw new InvalidOperationException("Choose a valid date range.");
                savedRange=_store.LoadRecent(Int32.MaxValue).Where(x=>x.Timestamp.Date>=dnsStart.SelectedDate.Value &&
                    x.Timestamp.Date<=dnsEnd.SelectedDate.Value).ToList();
                DomainTimeFilter.SelectedIndex=5;
                RefreshDomainAnalytics();Navigate("Domains");
            })));
            panel.Children.Add(LabelText("Local storage",18));
            panel.Children.Add(LabelText("Stop the DNS monitor before deleting history. These actions permanently remove records from this computer only. Previously exported reports are unchanged."));
            panel.Children.Add(Row(ActionButton("Remove older than 30 days",()=>PruneDns(30)),
                ActionButton("Remove older than 7 days",()=>PruneDns(7)),ActionButton("Clear DNS history",()=>PruneDns(0))));
        }
        List<DomainEvent> savedRange=new List<DomainEvent>();
        IEnumerable<DomainEvent> DomainSource()
        {
            if(DomainTimeFilter!=null && DomainTimeFilter.SelectedIndex==5)return savedRange;
            return _events;
        }
        void PruneDns(int days)
        {
            if(_monitor.IsRunning)throw new InvalidOperationException("Stop the DNS monitor first.");
            if(MessageBox.Show(days==0?"Delete all saved DNS requests?":"Delete requests older than "+days+" days?",
                "Confirm permanent deletion",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            _store.RemoveBefore(days==0?DateTime.MaxValue:DateTime.Now.AddDays(-days));
            savedRange.Clear();_events.Clear();
            foreach(var entry in _store.LoadRecent(5000))_events.Add(entry);
            DomainTimeFilter.SelectedIndex=4;
            RefreshDomainAnalytics();UpdateCounts();
            profile.Children.Clear();
            profile.Children.Add(LabelText("Reopen the device to refresh its DNS history."));
            MessageBox.Show("Saved DNS history updated.","NetWatch");
        }
        [System.Runtime.InteropServices.DllImport("iphlpapi.dll")]
        static extern uint GetExtendedTcpTable(IntPtr buffer,ref int size,bool sort,int family,int tableClass,uint reserved);
        sealed class AppRow
        {
            public string Application{get;set;}
            public int PID{get;set;}
            public int IPv4{get;set;}
            public int IPv6{get;set;}
            public int Connections {get{return IPv4+IPv6;}}
        }
        // OWNER_PID_CONNECTIONS. Keep counts only, excluding loopback.
        static List<AppRow> AppSnapshot()
        {
            var rows=new Dictionary<int,AppRow>();
            foreach(int family in new[]{2,23})
            {
                int size=0;
                uint code=GetExtendedTcpTable(IntPtr.Zero,ref size,false,family,4,0);
                if(code==50 || code==232)continue;
                for(int retry=0;code==122 && retry<4;retry++){
                    int length=size;
                    var buffer=System.Runtime.InteropServices.Marshal.AllocHGlobal(length);
                    try{
                        code=GetExtendedTcpTable(buffer,ref size,false,family,4,0);
                        if(code!=0)continue;
                        int stride=family==2?24:56;
                        int count=System.Runtime.InteropServices.Marshal.ReadInt32(buffer);
                        if(count<0 || count>(length-4)/stride)throw new InvalidDataException("Invalid TCP snapshot.");
                        for(int i=0;i<count;i++){
                            var row=IntPtr.Add(buffer,4+i*stride);
                            if(System.Runtime.InteropServices.Marshal.ReadInt32(row,family==2?0:48)!=5)continue;
                            var addr=new byte[family==2?4:16];
                            System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(row,family==2?12:24),addr,0,addr.Length);
                            var remote=new IPAddress(addr);
                            if(IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6?remote.MapToIPv4():remote))continue;
                            int pid=System.Runtime.InteropServices.Marshal.ReadInt32(row,stride-4);
                            AppRow app;
                            if(!rows.TryGetValue(pid,out app)){
                                string name="Unavailable";
                                try{using(var process=System.Diagnostics.Process.GetProcessById(pid))name=process.ProcessName;}
                                catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                                rows[pid]=app=new AppRow{Application=name,PID=pid};
                            }
                            if(family==2)app.IPv4++;else app.IPv6++;
                        }
                    }finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer);}
                }
                if(code!=0)throw new System.ComponentModel.Win32Exception((int)code);
            }
            return rows.Values.OrderByDescending(x=>x.Connections).ThenBy(x=>x.Application).ToList();
        }
        void InitApps()
        {
            var panel=new StackPanel();
            var page=Page("Apps on this PC",panel);
            var grid=Table(350);
            var summary=LabelText("",14);
            var filter=new TextBox{Width=185,Padding=new Thickness(6),Margin=new Thickness(4),ToolTip="Process name or PID"};
            var live=new CheckBox{Content="Every 5 seconds",VerticalAlignment=VerticalAlignment.Center};
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
            var data=new List<AppRow>();
            string stamp="";
            bool busy=false;
            Action show=()=>{
                string q=filter.Text.Trim();
                var visible=data.Where(r=>r.Application.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0 || r.PID.ToString().Contains(q)).ToList();
                grid.ItemsSource=visible;
                summary.Text=stamp+"    •    "+visible.Count+" processes    /    "+visible.Sum(r=>r.Connections)+" established TCP connections";
            };
            Func<Task> refresh=async()=>{
                if(busy || !page.IsSelected || !IsLoaded)return;
                busy=true;
                try{
                    var snapshot=await Task.Run(()=>AppSnapshot());
                    if(!page.IsSelected)return;
                    data=snapshot;stamp=DateTime.Now.ToString("T");show();
                }catch(Exception ex){data.Clear();grid.ItemsSource=null;summary.Text=ex.Message;}
                finally{busy=false;}
            };
            var update=new Button{Content="Refresh"};
            update.Click+=async(s,e)=>await refresh();
            timer.Tick+=async(s,e)=>await refresh();
            live.Checked+=(s,e)=>timer.Start();
            live.Unchecked+=(s,e)=>timer.Stop();
            WorkspaceTabs.SelectionChanged+=async(s,e)=>{if(e.OriginalSource==WorkspaceTabs && page.IsSelected)await refresh();};
            WorkspaceTabs.SelectionChanged+=(s,e)=>{if(e.OriginalSource==WorkspaceTabs && !page.IsSelected){timer.Stop();live.IsChecked=false;grid.ItemsSource=null;data.Clear();}};
            Closed+=(s,e)=>timer.Stop();
            filter.TextChanged+=(s,e)=>show();
            panel.Children.Add(LabelText("Apps on this PC",25));
            panel.Children.Add(LabelText("Local Windows processes with established TCP connections, including LAN and idle connections. Excludes loopback and UDP. Counts cannot measure bandwidth or prove active use.",14));
            panel.Children.Add(Row(LabelText("Search"),filter,update,live,ActionButton("Export CSV",()=>{
                var active=grid.ItemsSource as List<AppRow>;
                if(active==null || active.Count==0)return;
                Export("local-apps",new[]{new[]{"Time","Process","PID","IPv4","IPv6","Connections"}}.Concat(active.Select(x=>new[]{stamp,x.Application,x.PID.ToString(),x.IPv4.ToString(),x.IPv6.ToString(),x.Connections.ToString()})));
            })));
            panel.Children.Add(summary);panel.Children.Add(grid);
        }
        void InitHealth()
        {
            healthPage.Children.Add(LabelText("Network health",25));
            healthPage.Children.Add(LabelText("Checks run from this PC. Tests the local gateway, DNS for example.com and ICMP to 1.1.1.1. A missing reply may indicate filtering."));
            var repeat=new CheckBox{Content="Repeat every minute",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8)};
            repeat.Checked+=(s,e)=>{healthTimer.Start();RunChecks();};
            repeat.Unchecked+=(s,e)=>healthTimer.Stop();
            healthTimer.Tick+=(s,e)=>RunChecks();
            healthPage.Children.Add(Row(ActionButton("Check now",RunChecks),repeat));
            healthPage.Children.Add(health);
            healthPage.Children.Add(LabelText("DNS lookup",16));
            var name=new TextBox{Text="example.com",Width=230,Padding=new Thickness(7)};
            var lookup=new Button{Content="Resolve"};
            var answer=LabelText("");
            lookup.Click+=async(s,e)=>{
                lookup.IsEnabled=false;
                try{answer.Text=String.Join(", ",(await Dns.GetHostAddressesAsync(name.Text.Trim())).Select(x=>x.ToString()));}
                catch(Exception ex){answer.Text=ex.Message;}
                finally{lookup.IsEnabled=true;}
            };
            healthPage.Children.Add(Row(name,lookup));healthPage.Children.Add(answer);
            var trace=new Button{Content="Trace route to 1.1.1.1"};
            var route=LabelText("");
            trace.Click+=async(s,e)=>{
                trace.IsEnabled=false;route.Text="";
                try{using(var ping=new Ping()){
                    for(int ttl=1;ttl<=24 && IsVisible;ttl++){
                        var hop=await ping.SendPingAsync(IPAddress.Parse("1.1.1.1"),800,new byte[16],new PingOptions(ttl,false));
                        route.Text+=ttl+"     "+(hop.Status==IPStatus.TimedOut?"*":Convert.ToString(hop.Address))+"     "+hop.Status+Environment.NewLine;
                        if(hop.Status==IPStatus.Success)break;
                    }
                }}catch(Exception ex){route.Text+=ex.Message;}finally{trace.IsEnabled=true;}
            };
            healthPage.Children.Add(trace);healthPage.Children.Add(route);
        }
        async void RunChecks()
        {
            if(checking)return;
            checking=true;health.Text="Checking…";
            try{
                var result=await Task.Run(()=>{
                    string gateway=GetDefaultGatewayIPv4();
                    string local=PrivateIp(gateway)?PingOne(gateway):"Unavailable";
                    bool dns=false;
                    try{dns=Dns.GetHostAddresses("example.com").Length>0;}catch{}
                    var responses=Enumerable.Range(0,4).Select(i=>PingOne("1.1.1.1")).ToList();
                    int lost=responses.Count(r=>!r.StartsWith("Reply"));
                    return new[]{ "Gateway "+gateway+"  "+local+"     •     DNS "+(dns?"resolved":"failed")+"     •     ICMP nonresponse "+lost*25+"% (4 probes)",
                        String.Join("    /    ",responses),local.StartsWith("Reply")+" "+dns+" "+lost};
                });
                healthSummary=DateTime.Now.ToString("HH:mm:ss")+"   "+result[0];
                health.Text=healthSummary+Environment.NewLine+result[1];
                if(lastHealth!=result[2])Note(result[0]);
                lastHealth=result[2];RefreshOperations();
            }catch(Exception ex){health.Text=ex.Message;}finally{checking=false;}
        }
        static string QuoteField(string x)
        {
            var s=Clean(x);
            if(s.Length>0 && "=+-@".Contains(s[0]))s="'"+s;
            return "\""+s.Replace("\"","\"\"")+"\"";
        }
        static void Export(string name,IEnumerable<string[]> rows)
        {
            var dialog=new SaveFileDialog{FileName="NetWatch-"+name+".csv",Filter="CSV|*.csv"};
            if(dialog.ShowDialog()==true)File.WriteAllLines(dialog.FileName,rows.Select(r=>String.Join(",",r.Select(QuoteField))),new UTF8Encoding(true));
        }
        void ExportUsage()
        {
            RefreshUsage();
            Export("usage",new[]{new[]{"From","Through","Device","Identity","Estimated download","Estimated upload","Total","Observed d.hh:mm:ss"}}
                .Concat(usageRows.Select(r=>new[]{since.Text,until.Text,r.Device,r.Identity,r.Download,r.Upload,r.Total,r.Coverage})));
        }
        void ExportInventory()
        {
            Export("inventory",new[]{new[]{"Device","IP","MAC","Router","LAN","Link","Last seen","Group","Vendor","Notes"}}
                .Concat(Combined().Select(d=>new[]{Display(d),d.IpAddress,d.MacAddress,d.Status,d.LanCheck,d.PortType,d.LastSeenText,Metadata(d)[1],Metadata(d)[2],Metadata(d)[3]})));
        }
        void PrintReport()
        {
            var dialog=new PrintDialog();
            if(dialog.ShowDialog()!=true)return;
            var doc=new System.Windows.Documents.FlowDocument{ColumnWidth=Double.PositiveInfinity,FontSize=12,PagePadding=new Thickness(42)};
            Action<string> line=value=>doc.Blocks.Add(new System.Windows.Documents.Paragraph(new System.Windows.Documents.Run(value)));
            line("NetWatch    /    "+DateTime.Now.ToString("g"));
            line(healthSummary);
            foreach(var d in Combined())line(Display(d)+"    "+d.IpAddress+"    "+d.MacAddress+"    "+d.Status+"    "+d.LastSeenText);
            RefreshUsage();
            line("Estimated usage    "+since.Text+" – "+until.Text);
            foreach(var row in usageRows)line(row.Device+"    "+row.Identity+"    "+row.Total+"    "+row.Coverage);
            var pages=((System.Windows.Documents.IDocumentPaginatorSource)doc).DocumentPaginator;
            pages.PageSize=new Size(dialog.PrintableAreaWidth,dialog.PrintableAreaHeight);
            dialog.PrintDocument(pages,"NetWatch network report");
        }
    }
}
