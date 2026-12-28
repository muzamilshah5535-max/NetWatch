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
