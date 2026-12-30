using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Data;
using System.Windows.Threading;

namespace NetWatch
{
    public partial class MainWindow
    {
        const string Strings=@"Bandwidth|بینڈوڈتھ|عرض النطاق|Ancho de banda
Refresh adapters|اڈاپٹر تازہ کریں|تحديث المحولات|Actualizar adaptadores
Reset session|سیشن دوبارہ شروع کریں|إعادة ضبط الجلسة|Reiniciar sesión
Copy summary|خلاصہ نقل کریں|نسخ الملخص|Copiar resumen
Apps on this PC|اس کمپیوٹر کی ایپس|تطبيقات الحاسوب|Apps de este PC
Refresh|تازہ کریں|تحديث|Actualizar
Search|تلاش|بحث|Buscar
Every 5 seconds|ہر پانچ سیکنڈ|كل ٥ ثوانٍ|Cada 5 segundos
Double-click a row for details|تفصیلات کے لیے دو بار کلک کریں|انقر مرتين لعرض التفاصيل|Doble clic para ver detalles
Inventory|آلات کی فہرست|قائمة الأجهزة|Inventario
Named devices|نام والے آلات|أجهزة مسماة|Con nombre
With MAC|میک کے ساتھ|بعنوان MAC|Con MAC
Local observations only. Connect a router to verify status and rates.|صرف مقامی ریکارڈ۔ حالت اور رفتار جاننے کے لیے راؤٹر جوڑیں۔|رصد محلي فقط. صل الموجّه للتحقق من الحالة والسرعة.|Solo datos locales. Conecta un router para verificar estado y velocidad.
No matches. Try another name, IP or MAC.|کوئی نتیجہ نہیں۔ دوسرا نام یا پتہ آزمائیں۔|لا نتائج. جرّب اسما أو عنوانا آخر.|Sin resultados. Prueba otro nombre, IP o MAC.
No devices yet. Refresh the local inventory or connect a router.|آلات کی فہرست تازہ کریں یا راؤٹر جوڑیں۔|حدّث قائمة الأجهزة أو صل الموجّه.|Actualiza el inventario o conecta un router.
Dashboard|ڈیش بورڈ|لوحة التحكم|Panel
Devices|آلات|الأجهزة|Dispositivos
Routers|راؤٹرز|الموجّهات|Routers
Domains|ڈومینز|النطاقات|Dominios
Traffic|ٹریفک|حركة البيانات|Tráfico
DNS monitor|ڈی این ایس نگرانی|مراقبة DNS|Monitor DNS
Setup & limits|ترتیبات اور حدود|الإعدادات والقيود|Ajustes y límites
Device profile|آلے کی تفصیل|ملف الجهاز|Perfil del equipo
Data usage|ڈیٹا کا استعمال|استهلاك البيانات|Uso de datos
Network health|نیٹ ورک کی حالت|صحة الشبكة|Estado de red
Topology|نیٹ ورک کا نقشہ|خريطة الشبكة|Mapa de red
Alerts & reports|اطلاعات اور رپورٹس|التنبيهات والتقارير|Alertas e informes
DNS history|ڈی این ایس ریکارڈ|سجل DNS|Historial DNS
Network overview|نیٹ ورک کا جائزہ|نظرة عامة على الشبكة|Resumen de red
Find a device|آلہ تلاش کریں|البحث عن جهاز|Buscar dispositivo
Open profile|تفصیل دیکھیں|فتح الملف|Abrir perfil
ONLINE|آن لائن|متصل|EN LÍNEA
OFFLINE|آف لائن|غير متصل|SIN CONEXIÓN
↓  DOWNLOAD|↓ ڈاؤن لوڈ|↓ تنزيل|↓ DESCARGA
↑  UPLOAD|↑ اپ لوڈ|↑ رفع|↑ SUBIDA
Router IP address|راؤٹر کا آئی پی|عنوان الموجّه|IP del router
Username|صارف کا نام|اسم المستخدم|Usuario
Password|پاس ورڈ|كلمة المرور|Contraseña
Router password|راؤٹر پاس ورڈ|كلمة مرور الموجّه|Contraseña del router
Connect & sync|رابطہ اور مطابقت|اتصال ومزامنة|Conectar y sincronizar
Refresh router list|فہرست تازہ کریں|تحديث القائمة|Actualizar lista
Auto-refresh|خودکار تازہ کاری|تحديث تلقائي|Actualizar automáticamente
Use HTTPS|HTTPS استعمال کریں|استخدام HTTPS|Usar HTTPS
Device name|آلے کا نام|اسم الجهاز|Nombre del equipo
IP address|آئی پی پتہ|عنوان IP|Dirección IP
MAC address|میک پتہ|عنوان MAC|Dirección MAC
Last seen|آخری بار دیکھا گیا|آخر ظهور|Última vez
Router status|راؤٹر کی حالت|حالة الموجّه|Estado del router
Device|آلہ|جهاز|Dispositivo
Group|گروپ|مجموعة|Grupo
Vendor|کمپنی|الشركة|Fabricante
Notes|نوٹس|ملاحظات|Notas
Alias|عرف|اسم مستعار|Alias
Save|محفوظ کریں|حفظ|Guardar
Today|آج|اليوم|Hoy
Last 7 days|گزشتہ سات دن|آخر ٧ أيام|Últimos 7 días
This month|یہ مہینہ|هذا الشهر|Este mes
Last 30 days|گزشتہ تیس دن|آخر ٣٠ يومًا|Últimos 30 días
Custom|اپنی تاریخیں|مخصص|Personalizado
Apply|لاگو کریں|تطبيق|Aplicar
Check now|ابھی جانچیں|تحقق الآن|Comprobar ahora
Repeat every minute|ہر منٹ دہرائیں|تكرار كل دقيقة|Repetir cada minuto
DNS lookup|ڈی این ایس تلاش|استعلام DNS|Consulta DNS
Resolve|تلاش کریں|استعلام|Resolver
Activity & reports|سرگرمی اور رپورٹس|النشاط والتقارير|Actividad e informes
Export events|واقعات برآمد کریں|تصدير الأحداث|Exportar eventos
Export CSV|سی ایس وی برآمد کریں|تصدير CSV|Exportar CSV
Print / PDF|پرنٹ / پی ڈی ایف|طباعة / PDF|Imprimir / PDF
Start DNS monitor|نگرانی شروع کریں|بدء المراقبة|Iniciar monitor DNS
Stop|روکیں|إيقاف|Detener
Refresh devices|آلات تازہ کریں|تحديث الأجهزة|Actualizar equipos
Search domain|ڈومین تلاش کریں|البحث عن نطاق|Buscar dominio
Time range|دورانیہ|الفترة|Intervalo
Load dates|تاریخیں لوڈ کریں|تحميل الفترة|Cargar fechas
Clear DNS history|ڈی این ایس ریکارڈ مٹائیں|مسح سجل DNS|Borrar historial DNS
Router connections|راؤٹر کے رابطے|اتصالات الموجّه|Conexiones del router
Local network|مقامی نیٹ ورک|الشبكة المحلية|Red local
Router connection|راؤٹر کنکشن|اتصال الموجّه|Conexión del router
Use local inventory without a router login.|راؤٹر لاگ ان کے بغیر مقامی آلات دیکھیں۔|اعرض الأجهزة المحلية دون تسجيل دخول.|Consulta los equipos sin iniciar sesión en el router.
Help|مدد|مساعدة|Ayuda
Dark|گہرا|داكن|Oscuro
Light|ہلکا|فاتح|Claro";
        const string HelpRows=@"Bandwidth|Measures one Windows adapter while this page is open. Router counters are separate.|یہ صفحہ کمپیوٹر کے ایک اڈاپٹر کی رفتار دکھاتا ہے۔|قياس محول واحد على هذا الحاسوب فقط.|Mide un adaptador local mientras esta página está abierta.
Apps on this PC|Counts local TCP connections by process. Refresh stops when you leave.|مقامی پروگرام کے ٹی سی پی کنکشن۔ صفحہ بدلنے پر نگرانی رک جاتی ہے۔|اتصالات هذا الحاسوب حسب العملية. يتوقف التحديث عند المغادرة.|Conexiones TCP locales por proceso. La actualización se detiene al salir.
Dashboard|Double-click a row for details. Local observations do not confirm online status.|تفصیل کے لیے دو بار کلک کریں۔ مقامی فہرست آن لائن ہونے کا ثبوت نہیں۔|انقر مرتين للتفاصيل. الرصد المحلي لا يثبت الاتصال.|Haz doble clic para ver detalles. La detección local no confirma conexión.
Devices|Refresh local network observations. Names may be unavailable.|مقامی فہرست تازہ کریں۔ نام دستیاب نہ بھی ہوں۔|حدّث الرصد المحلي. قد لا تتوفر الأسماء.|Actualiza la lista local. Puede faltar el nombre.
Routers|Use local mode without credentials. Huawei sync reads device status. Auto-refresh samples rates.|مقامی موڈ میں پاس ورڈ درکار نہیں۔ ہواوے سے حالت اور رفتار ملتی ہے۔|الوضع المحلي بلا كلمة مرور. مزامنة هواوي تقرأ الحالة والسرعة.|El modo local no pide claves. Huawei permite consultar estado y tasas.
Domains|Filter DNS requests by device and date. They do not prove page visits.|آلے اور تاریخ کے حساب سے درخواستیں دیکھیں۔ یہ صفحہ دیکھنے کا ثبوت نہیں۔|صفّ الطلبات حسب الجهاز والتاريخ. لا تثبت زيارة الصفحات.|Filtra por equipo y fecha. Una consulta no prueba una visita.
DNS monitor|Only enable on an authorized network. Clients must use this PC for DNS.|صرف مجاز نیٹ ورک پر چلائیں۔ آلات کا ڈی این ایس یہ کمپیوٹر ہو۔|شغّلها بإذن فقط. يجب استخدام هذا الحاسوب لخدمة DNS.|Solo con permiso. Los equipos deben usar este PC como DNS.
Traffic|Samples show rates in bytes per second when available.|دستیاب رفتار بائٹس فی سیکنڈ میں ہے۔|العينات بالبايت في الثانية عند توفرها.|Las muestras indican bytes por segundo.
Data usage|Estimates require consecutive router samples. Missing intervals are excluded.|تخمینے کے لیے مسلسل پیمائش ضروری ہے۔ وقفے شامل نہیں۔|التقدير يحتاج عينات متتالية ويستبعد الفجوات.|Se requieren muestras consecutivas. Se omiten los intervalos sin datos.
Device profile|Save a local alias and notes. A ping response only confirms LAN reachability.|مقامی نام اور نوٹس محفوظ کریں۔ پنگ صرف مقامی رابطہ بتاتی ہے۔|احفظ اسما وملاحظات محلية. الرد يثبت الاتصال المحلي فقط.|Guarda alias y notas locales. El ping solo confirma conexión local.
Network health|Checks run from this computer. Some networks block ping.|ٹیسٹ اس کمپیوٹر سے ہوتے ہیں۔ پنگ بند ہو سکتی ہے۔|الفحوص من هذا الحاسوب. قد تُحجب الردود.|Las pruebas salen de este PC. La red puede bloquear ping.
Topology|Select a device to inspect it. Groups reflect reported connections.|تفصیل کے لیے آلہ منتخب کریں۔ گروپ رابطے کے مطابق ہیں۔|اختر جهازا للتفاصيل. التجميع حسب الاتصال المبلغ عنه.|Selecciona un dispositivo. Los grupos indican conexiones informadas.
Alerts & reports|Export local records as CSV or use Print for PDF. Protect device data.|سی ایس وی یا پی ڈی ایف بنائیں۔ معلومات محفوظ رکھیں۔|صدّر CSV أو اطبع PDF. احم بيانات الأجهزة.|Exporta CSV o imprime PDF. Protege los datos.
DNS history|Select dates to view saved requests. Clearing permanently deletes local history.|تاریخیں منتخب کریں۔ حذف کرنے سے مقامی ریکارڈ ہمیشہ کے لیے مٹتا ہے۔|حدد الفترة. المسح يحذف السجل المحلي نهائيا.|Elige fechas. Borrar elimina el historial local definitivamente.
Setup & limits|Review monitoring requirements before changing client DNS.|ڈی این ایس بدلنے سے پہلے شرائط پڑھیں۔|راجع المتطلبات قبل تغيير DNS.|Revisa los requisitos antes de cambiar DNS.";
        static Dictionary<string,string[]> Catalog(string data) {
            return data.Split('\n').Select(x=>x.TrimEnd('\r').Split('|')).ToDictionary(x=>x[0]);
        }
        readonly Dictionary<string,string[]> words=Catalog(Strings), guides=Catalog(HelpRows);
        int locale;
        bool night;
        string T(string key) {string[] row;return key!=null && words.TryGetValue(key,out row)?row[locale]:key;}
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,string> originals=new System.Runtime.CompilerServices.ConditionalWeakTable<object,string>();
        string Translate(object item,string value) {
            if(value==null)return null;
            string key;
            if(!originals.TryGetValue(item,out key)){
                if(!words.ContainsKey(value))return value;
                originals.Add(item,value);key=value;
            }
            return T(key);
        }
        void Localize(DependencyObject node)
        {
            if(node is Border) {
                var border=(Border)node;
                if((border.Tag as string)=="metric-icon")return;
                if(border.Background!=null)border.Background=night?new SolidColorBrush(Color.FromRgb(35,55,78)):Brushes.White;
            }
            if(node is Button && ((Button)node).Background==Blue){
                ((Button)node).Background=Paint(35,76,124);
            }
            if(node is CheckBox)((CheckBox)node).Foreground=night?Brushes.WhiteSmoke:Ink;
            if(node is DataGrid){
                StyleGrid((DataGrid)node);
                foreach(var col in ((DataGrid)node).Columns)if(col.Header is string)col.Header=Translate(col,(string)col.Header);
                return;
            }
            if(node is TextBlock){
                var t=(TextBlock)node;
                if(t==resultsLabel || t==emptyInventory){t.Foreground=night?Brushes.WhiteSmoke:Ink;return;}
                if(t.Foreground!=Teal && t.Foreground!=Blue)t.Foreground=night?Brushes.WhiteSmoke:Ink;
                else if(night)t.Foreground=Brushes.Gold;
                if((t.Tag as string)=="caption")t.Foreground=night?Paint(189,206,230):Paint(75,95,121);
                if((String.IsNullOrEmpty(t.Name) && t.Inlines.Count<=1 && words.ContainsKey(t.Text)) || originals.TryGetValue(t,out var ignored))
                    t.Text=Translate(t,t.Text);
                return;
            }
            if(node is System.Windows.Controls.Primitives.ButtonBase){
                var b=(System.Windows.Controls.Primitives.ButtonBase)node;
                if(b.Content is string)b.Content=Translate(b,(string)b.Content);
                return;
            }
            if(node is ComboBox){
                foreach(var c in ((ComboBox)node).Items.OfType<ComboBoxItem>())if(c.Content is string)c.Content=Translate(c,(string)c.Content);
                return;
            }
            if(node is ItemsControl || node is TextBox || node is PasswordBox)return;
            foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>().ToArray())Localize(child);
        }
        static Brush Paint(byte r,byte g,byte b){return new SolidColorBrush(Color.FromRgb(r,g,b));}
        void StyleGrid(DataGrid grid)
        {
            Brush surface=night?Paint(28,44,65):Brushes.White;
            Brush text=night?Brushes.WhiteSmoke:Ink;
            grid.Background=surface;grid.Foreground=text;
            grid.RowBackground=surface;
            grid.AlternatingRowBackground=night?Paint(32,49,71):Paint(248,250,253);
            grid.GridLinesVisibility=DataGridGridLinesVisibility.None;
            grid.RowHeight=36;grid.ColumnHeaderHeight=36;
            grid.BorderBrush=night?Paint(53,73,97):Paint(220,227,236);
            grid.BorderThickness=new Thickness(1);
            grid.SelectionUnit=DataGridSelectionUnit.FullRow;
            grid.Resources[SystemColors.HighlightBrushKey]=Paint(35,83,130);
            grid.Resources[SystemColors.InactiveSelectionHighlightBrushKey]=night?Paint(56,78,106):Paint(216,231,247);
            grid.Resources[SystemColors.InactiveSelectionHighlightTextBrushKey]=text;
            var header=new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader));
            header.Setters.Add(new Setter(Control.BackgroundProperty,night?Paint(41,60,84):Paint(232,238,246)));
            header.Setters.Add(new Setter(Control.ForegroundProperty,text));
            header.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(9,0,9,0)));
            header.Setters.Add(new Setter(Control.FontWeightProperty,FontWeights.SemiBold));
            grid.ColumnHeaderStyle=header;
            var cell=new Style(typeof(DataGridCell));
            cell.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(7,0,4,0)));
            cell.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty,VerticalAlignment.Center));
            grid.CellStyle=cell;
        }
        void ApplyPreferences()
        {
            WorkspaceTabs.FlowDirection=locale==1||locale==2?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
            WorkspaceTabs.TabStripPlacement=Dock.Left;
            WorkspaceTabs.FontFamily=new FontFamily(locale==1||locale==2?"Segoe UI, Tahoma":"Segoe UI Variable Text, Segoe UI");
            foreach(TabItem page in WorkspaceTabs.Items){
                page.Header=T((string)page.Tag);
                Localize((DependencyObject)page.Content);
            }
            foreach(var input in new Control[]{RouterHostBox,UpstreamBox,RouterPasswordBox,RouterUsernameBox,DevicesGrid,RouterDevicesGrid,inventory,usageGrid})
                input.FlowDirection=FlowDirection.LeftToRight;
            searchDevices.Background=night?Paint(32,49,71):Brushes.White;
            searchDevices.Foreground=night?Brushes.WhiteSmoke:Ink;
            searchDevices.CaretBrush=searchDevices.Foreground;
            searchDevices.BorderBrush=night?Paint(94,121,151):Paint(162,176,194);
            ThemeSwitch.Content=T(night?"Light":"Dark");
            HelpSwitch.ToolTip=T("Help");
            WorkspaceTabs.Background=night?Ink:Brushes.WhiteSmoke;
            Background=WorkspaceTabs.Background;
            foreach(TabItem page in WorkspaceTabs.Items){
                var panel=(FrameworkElement)page.Content;
                if(panel is Panel)((Panel)panel).Background=night?Ink:Brushes.WhiteSmoke;
                if(panel is Control)((Control)panel).Background=night?Ink:Brushes.WhiteSmoke;
            }
            logView.Background=night?Ink:Brushes.White;
            logView.Foreground=night?Brushes.WhiteSmoke:Ink;
            RefreshOperations();
        }
        void SetupWorkspace()
        {
            var order=new[]{"Dashboard","Devices","Apps on this PC","Device profile","Routers","Topology","Network health","Bandwidth","Traffic","Data usage","DNS monitor","Domains","DNS history","Alerts & reports","Setup & limits"};
            var pages=WorkspaceTabs.Items.Cast<TabItem>().OrderBy(x=>Array.IndexOf(order,(string)x.Header)).ToList();
            WorkspaceTabs.Items.Clear();
            foreach(var page in pages)WorkspaceTabs.Items.Add(page);
            WorkspaceTabs.SelectedIndex=0;
            var icons=new Dictionary<string,string>{
                {"Apps on this PC","\uE71D"},{"Dashboard","\uE80F"},{"Devices","\uE772"},{"Routers","\uE968"},{"Domains","\uE774"},
                {"Bandwidth","\uEC4A"},{"Traffic","\uE9D9"},{"Data usage","\uE9D2"},{"DNS monitor","\uE9D9"},{"DNS history","\uE81C"},
                {"Topology","\uEC27"},{"Network health","\uE95E"},{"Device profile","\uE77B"},
                {"Alerts & reports","\uEA8F"},{"Setup & limits","\uE713"}};
            foreach(TabItem page in WorkspaceTabs.Items){
                page.Tag=page.Header;
                string glyph;
                page.Uid=icons.TryGetValue((string)page.Tag,out glyph)?glyph:"\uE8A5";
            }
            var prefs=Lines("appearance.txt").FirstOrDefault()??"00";
            locale=prefs.Length>0 && prefs[0]>='0' && prefs[0]<='3'?prefs[0]-'0':0;
            night=prefs.EndsWith("1") && prefs.Length==2;
            LanguagePicker.SelectedIndex=locale;
            LanguagePicker.SelectionChanged+=(s,e)=>{locale=LanguagePicker.SelectedIndex;SaveAppearance();};
            ThemeSwitch.Click+=(s,e)=>{night=!night;SaveAppearance();};
            HelpSwitch.Click+=(s,e)=>{
                var item=WorkspaceTabs.SelectedItem as TabItem;
                string[] row;
                if(item!=null && guides.TryGetValue((string)item.Tag,out row))
                    MessageBox.Show(this,row[locale+1],T((string)item.Tag),MessageBoxButton.OK,MessageBoxImage.Information);
            };
            LocalMode.Click+=(s,e)=>{RefreshDevices();Navigate("Devices");};
            _devices.CollectionChanged+=(s,e)=>{
                if(updateQueued)return;
                updateQueued=true;
                Dispatcher.BeginInvoke(new Action(()=>{updateQueued=false;RefreshOperations();}),DispatcherPriority.Background);
            };
            ApplyPreferences();
        }
        bool updateQueued;
        void SaveAppearance(){
            SaveLines("appearance.txt",new[]{locale.ToString()+(night?"1":"0")});
            ApplyPreferences();
        }
        List<DevicePresenceRecord> Combined()
        {
            var result=_devicePresence.Items.ToList();
            var known=new HashSet<string>(result.Select(KeyOf));
            foreach(var device in _devices){
                var id=NetworkAnalytics.GetDeviceIdentityKey(device.MacAddress,device.IpAddress);
                if(id.Length==0 || !known.Add(id))continue;
                result.Add(new DevicePresenceRecord{DeviceName=device.DeviceName,IpAddress=device.IpAddress,MacAddress=device.MacAddress,
                    Status="Unknown",PortType="LAN",LastSeen=device.LastSeen});
            }
            return result;
        }
    }
}
