$ErrorActionPreference='Stop'
$src=Join-Path $env:SOURCE_DIR 'src\NetWatch'
foreach($file in 'Operations.cs','Usage.cs'){
    Copy-Item (Join-Path $PSScriptRoot $file) (Join-Path $src $file) -Force
}
function Replace-Required([string]$file,[string]$old,[string]$new){
    $path=Join-Path $src $file
    $value=[IO.File]::ReadAllText($path)
    if(!$value.Contains($old)){throw "Missing marker $old in $file"}
    [IO.File]::WriteAllText($path,$value.Replace($old,$new))
}
Replace-Required 'NetWatch.csproj' '</Project>' '<ItemGroup><Reference Include="System.Printing"/><Reference Include="ReachFramework"/><Compile Include="Operations.cs"/><Compile Include="Usage.cs"/></ItemGroup></Project>'
Replace-Required 'MainWindow.xaml.cs' 'InitializeComponent();' 'InitializeComponent(); Loaded += (sender,args) => InitializeOperations();'
Replace-Required 'MainWindow.xaml.cs' 'RecordTrafficSnapshot(found);' 'RecordTrafficSnapshot(found); OperationsSnapshot();'
Replace-Required 'MainWindow.xaml.cs' '_routerAutoRefreshTimer.Stop();' '_routerAutoRefreshTimer.Stop(); previousRates.Clear();'
Replace-Required 'Properties\AssemblyInfo.cs' '0.5.15.0' '0.6.0.0'
$tabs=@'
<TabControl x:Name="WorkspaceTabs" Grid.Row="1" TabStripPlacement="Left" Background="#F2F6FC" BorderThickness="0" Margin="6">
    <TabControl.ItemContainerStyle>
        <Style TargetType="TabItem">
            <Setter Property="Foreground" Value="#475569"/>
            <Setter Property="Template">
                <Setter.Value>
                    <ControlTemplate TargetType="TabItem">
                        <Border Background="{TemplateBinding Background}" CornerRadius="6" Padding="13,9" Width="156" Margin="3,1">
                            <ContentPresenter ContentSource="Header"/>
                        </Border>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
            <Setter Property="Background" Value="#F2F6FC"/>
            <Setter Property="FontSize" Value="13"/>
            <Setter Property="FontWeight" Value="SemiBold"/>
            <Style.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter Property="Background" Value="#DCE8FA"/></Trigger>
                <Trigger Property="IsSelected" Value="True">
                    <Setter Property="Background" Value="#174BB3"/>
                    <Setter Property="Foreground" Value="White"/>
                </Trigger>
            </Style.Triggers>
        </Style>
    </TabControl.ItemContainerStyle>
'@
Replace-Required 'MainWindow.xaml' '<TabControl Grid.Row="1" Margin="18">' $tabs
Replace-Required 'MainWindow.xaml' 'Header="Overview"' 'Header="DNS monitor"'
Replace-Required 'MainWindow.xaml' 'Home network visibility' 'Network operations   /   0.6.0'
Replace-Required 'MainWindow.xaml' 'Header="Device status" Binding="{Binding Status}" Width="105"/>' 'Header="Router status" Binding="{Binding Status}" Width="105"/><DataGridTextColumn Header="LAN" Binding="{Binding LanCheck}" Width="110"/><DataGridTextColumn Header="Internet" Binding="{Binding InternetCheck}" Width="90"/>'
$view=Join-Path $src 'MainWindow.xaml'
[IO.File]::WriteAllText($view,[IO.File]::ReadAllText($view).Replace('0.5.15','0.6.0'))
[xml]$xml=[IO.File]::ReadAllText($view)
Copy-Item (Join-Path $PSScriptRoot 'Operations.md') (Join-Path $env:SOURCE_DIR 'README.md') -Force
Replace-Required 'MainWindow.xaml' '<ComboBoxItem Content="Last 7 days"/>' '<ComboBoxItem Content="Last 7 days"/><ComboBoxItem Content="Saved dates" ToolTip="Load a range in DNS history first"/>'
Replace-Required 'MainWindow.xaml.cs' '_events, GetSelectedDomainKey(),' 'DomainSource(), GetSelectedDomainKey(),'
Replace-Required 'MainWindow.xaml.cs' 'foreach (DomainEvent item in filtered.Take(2000))' 'foreach (DomainEvent item in filtered)'
