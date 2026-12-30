param([string]$Exe)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom($Exe)
[System.Windows.Application]::ResourceAssembly=$assembly
$app=New-Object NetWatch.App
$app.InitializeComponent()
$window=New-Object NetWatch.MainWindow
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$type=$window.GetType()
$type.GetMethod('InitializeOperations',$flags).Invoke($window,$null)
$tabs=$window.FindName('WorkspaceTabs')
$picker=$window.FindName('LanguagePicker')
if(!$tabs -or $tabs.Items.Count -lt 12 -or $picker.Items.Count -ne 4){throw 'Missing workspace pages or language options'}
$rows=$type.GetField('_devices',$flags).GetValue($window)
$rows.Clear()
$sample=New-Object NetWatch.DeviceRecord
$sample.IpAddress='192.0.2.33'
$sample.MacAddress='02:00:00:00:00:33'
$sample.DeviceName='Fixture'
$rows.Add($sample)
$rows.Add($sample)
$combined=$type.GetMethod('Combined',$flags).Invoke($window,$null)
$matchesFound=@($combined | Where-Object {$_.MacAddress -eq $sample.MacAddress})
if($matchesFound.Count -ne 1 -or $matchesFound[0].Status -ne 'Unknown'){throw 'Local inventory regression'}
$headers=@()
foreach($index in 0,1,2,3){
    $picker.SelectedIndex=$index
    $headers+=$tabs.Items[0].Header
    if(($index -eq 1 -or $index -eq 2) -ne ($tabs.FlowDirection -eq 'RightToLeft')){throw 'Incorrect layout direction'}
    foreach($tab in $tabs.Items){$tabs.SelectedItem=$tab}
}
if(($headers|Sort-Object -Unique).Count -ne 4){throw 'Translation regression'}
$picker.SelectedIndex=0
if($tabs.Items[0].Header -ne 'Dashboard'){throw 'English restoration failed'}
Write-Host 'Workspace languages, direction and simulated local inventory passed'
$rows.Clear()
foreach($n in 1..5){
 $demo=New-Object NetWatch.DeviceRecord
 $demo.IpAddress="192.0.2.$n"
 $demo.MacAddress="02:00:00:00:00:0$n"
 $demo.DeviceName=@("Atlas","Studio PC","Office printer","Guest tablet","Unknown")[$n-1]
 $rows.Add($demo)
}
$tabs.SelectedIndex=0
$window.Width=1180
$window.Height=740
$window.Show()
foreach ($mode in 'light','dark') {
    if($mode -eq 'dark'){
        $window.FindName('ThemeSwitch').RaiseEvent([System.Windows.RoutedEventArgs]::new([System.Windows.Controls.Button]::ClickEvent))
    }
    $window.UpdateLayout()
    $window.Dispatcher.Invoke([Action]{},[System.Windows.Threading.DispatcherPriority]::ApplicationIdle)
    $root=$window.Content
    $image=New-Object System.Windows.Media.Imaging.RenderTargetBitmap([int]$root.ActualWidth,[int]$root.ActualHeight,96,96,[System.Windows.Media.PixelFormats]::Pbgra32)
    $image.Render($root)
    $png=New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $png.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($image))
    $stream=[IO.File]::Create((Join-Path $PWD "preview-$mode.png"))
    try{$png.Save($stream)}finally{$stream.Dispose()}
}
$static=[Reflection.BindingFlags]'NonPublic,Static'
$rows=$type.GetMethod('AppSnapshot',$static).Invoke($null,$null)
foreach($entry in $rows){if($entry.Connections -ne ($entry.IPv4+$entry.IPv6)){throw 'App connection total mismatch'}}
Write-Host 'Windows local TCP snapshot passed'
# No network call or real credentials. Simulate an active client and pending timer.
$client=New-Object NetWatch.HuaweiRouterClient('192.168.100.1','fixture','fixture',$false)
$disposed=$client.GetType().GetField('_disposed',$flags)
$type.GetField('_huaweiRouter',$flags).SetValue($window,$client)
$timer=$type.GetField('_routerAutoRefreshTimer',$flags).GetValue($window)
$timer.Interval=[TimeSpan]::FromMinutes(5)
$timer.Start()
$type.GetMethod('StopButton_Click',$flags).Invoke($window,@($null,$null))
if($disposed.GetValue($client) -or !$timer.IsEnabled){throw 'DNS Stop broke router polling'}
$delta=$type.GetMethod('RateDelta',$static)
$rates=$delta.Invoke($null,@([long]100,[long]200,[long]1100,[long]700,[double]2))
if($rates[0] -ne 500 -or $rates[1] -ne 250){throw 'Adapter rate calculation failed'}
foreach($seconds in 0,10){
    if($null -ne $delta.Invoke($null,@([long]10,[long]20,[long]50,[long]90,[double]$seconds))){throw 'Invalid sample gap accepted'}
}
if($null -ne $delta.Invoke($null,@([long]100,[long]200,[long]50,[long]300,[double]2))){throw 'Counter reset accepted'}
Write-Host 'Windows adapter delta, gap and reset tests passed'
$window.Close()
if(!$disposed.GetValue($client) -or $timer.IsEnabled){throw 'Shutdown leaked router resources'}
Write-Host 'DNS stop isolation and window shutdown passed'
