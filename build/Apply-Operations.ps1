$ErrorActionPreference='Stop'
$src=Join-Path $env:SOURCE_DIR 'src\NetWatch'
foreach($file in 'Operations.cs','Usage.cs','Workspace.cs'){
    Copy-Item (Join-Path $PSScriptRoot $file) (Join-Path $src $file) -Force
}
function Replace-Required([string]$file,[string]$old,[string]$new){
    $path=Join-Path $src $file
    $value=[IO.File]::ReadAllText($path)
    if(!$value.Contains($old)){throw "Missing marker $old in $file"}
    [IO.File]::WriteAllText($path,$value.Replace($old,$new))
}
Replace-Required 'NetWatch.csproj' '</Project>' '<ItemGroup><Reference Include="System.Printing"/><Reference Include="ReachFramework"/><Compile Include="Operations.cs"/><Compile Include="Usage.cs"/><Compile Include="Workspace.cs"/></ItemGroup></Project>'
Replace-Required 'MainWindow.xaml.cs' 'InitializeComponent();' 'InitializeComponent(); Loaded += (sender,args) => InitializeOperations();'
Replace-Required 'MainWindow.xaml.cs' 'RecordTrafficSnapshot(found);' 'RecordTrafficSnapshot(found); OperationsSnapshot();'
Replace-Required 'MainWindow.xaml.cs' '_routerAutoRefreshTimer.Stop();' '_routerAutoRefreshTimer.Stop(); previousRates.Clear();'
Replace-Required 'Properties\AssemblyInfo.cs' '0.5.15.0' '0.6.1.0'
$tabs=@'
<TabControl x:Name="WorkspaceTabs" Grid.Row="1" TabStripPlacement="Left" Background="#F2F6FC" BorderThickness="0" Margin="6">
    <TabControl.ItemContainerStyle>
        <Style TargetType="TabItem">
            <Setter Property="Foreground" Value="#475569"/>
            <Setter Property="Template">
                <Setter.Value>
                    <ControlTemplate TargetType="TabItem">
                        <Border Background="{TemplateBinding Background}" CornerRadius="6" Padding="13,9" Width="176" Margin="3,1">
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
                    <Setter Property="Background" Value="#10243B"/>
                    <Setter Property="Foreground" Value="#F4CD79"/>
                </Trigger>
            </Style.Triggers>
        </Style>
    </TabControl.ItemContainerStyle>
'@
Replace-Required 'MainWindow.xaml' '<TabControl Grid.Row="1" Margin="18">' $tabs
Replace-Required 'MainWindow.xaml' 'Header="Overview"' 'Header="DNS monitor"'
Replace-Required 'MainWindow.xaml' 'Home network visibility' 'Network operations   /   0.6.1'
Replace-Required 'MainWindow.xaml' 'Header="Device status" Binding="{Binding Status}" Width="105"/>' 'Header="Router status" Binding="{Binding Status}" Width="105"/><DataGridTextColumn Header="LAN" Binding="{Binding LanCheck}" Width="110"/><DataGridTextColumn Header="Internet" Binding="{Binding InternetCheck}" Width="90"/>'
$view=Join-Path $src 'MainWindow.xaml'
[IO.File]::WriteAllText($view,[IO.File]::ReadAllText($view).Replace('0.5.15','0.6.1'))
[xml]$xml=[IO.File]::ReadAllText($view)
Copy-Item (Join-Path $PSScriptRoot 'Operations.md') (Join-Path $env:SOURCE_DIR 'README.md') -Force
Replace-Required 'MainWindow.xaml' '<ComboBoxItem Content="Last 7 days"/>' '<ComboBoxItem Content="Last 7 days"/><ComboBoxItem Content="Saved dates" ToolTip="Load a range in DNS history first"/>'
Replace-Required 'MainWindow.xaml.cs' '_events, GetSelectedDomainKey(),' 'DomainSource(), GetSelectedDomainKey(),'
Replace-Required 'MainWindow.xaml.cs' 'foreach (DomainEvent item in filtered.Take(2000))' 'foreach (DomainEvent item in filtered)'
Replace-Required 'MainWindow.xaml' 'Header="Huawei Router"' 'Header="Routers"'
$routerModes=@'
<TextBlock Text="Router connection" FontSize="22" FontWeight="SemiBold"/>
<WrapPanel VerticalAlignment="Center">
    <Button x:Name="LocalMode" Content="Local network"/>
    <TextBlock Text="Use local inventory without a router login." VerticalAlignment="Center" Margin="6"/>
</WrapPanel>
<TextBlock Text="Huawei   /   HG8145V5" FontSize="16" FontWeight="SemiBold" Margin="0,4"/>
'@
Replace-Required 'MainWindow.xaml' '<TextBlock Text="Read connected devices from your Huawei router" FontSize="22" FontWeight="SemiBold" Foreground="#172033"/>' $routerModes
$brand=@'
<StackPanel Orientation="Horizontal">
  <Viewbox Width="36" Height="36" Margin="0,0,11,0">
    <Canvas Width="40" Height="40">
      <Path Stroke="#F0CA77" StrokeThickness="2" Data="M20,2 L36,11 36,29 20,38 4,29 4,11 Z M11,27 L11,13 29,27 29,13"/>
      <Ellipse Canvas.Left="8" Canvas.Top="10" Width="6" Height="6" Fill="#F0CA77"/>
      <Ellipse Canvas.Left="26" Canvas.Top="24" Width="6" Height="6" Fill="#F0CA77"/>
    </Canvas>
  </Viewbox>
  <TextBlock Text="NetWatch" Foreground="White" FontFamily="Segoe UI Variable Display, Segoe UI" FontSize="25" FontWeight="SemiBold"/>
</StackPanel>
'@
Replace-Required 'MainWindow.xaml' '<TextBlock Text="NetWatch" Foreground="White" FontSize="25" FontWeight="Bold"/>' $brand
$actions=@'
<ComboBox x:Name="LanguagePicker" Width="116" Height="32" VerticalContentAlignment="Center" Margin="0,0,8,0" AutomationProperties.Name="Language">
    <ComboBoxItem Content="English"/><ComboBoxItem Content="اردو"/><ComboBoxItem Content="العربية"/><ComboBoxItem Content="Español"/>
</ComboBox>
<Button x:Name="ThemeSwitch" Content="Dark" MinWidth="74" Background="#F0CA77" Foreground="#101827" BorderThickness="0" Height="34" Padding="8,3"/>
<Button x:Name="HelpSwitch" Content="?" Width="32" Height="32" Margin="10,0,20,0" AutomationProperties.Name="Page help">
    <Button.Template>
        <ControlTemplate TargetType="Button">
            <Border Background="#172A44" BorderBrush="#F0CA77" BorderThickness="1.5" CornerRadius="16">
                <TextBlock Text="?" HorizontalAlignment="Center" VerticalAlignment="Center" Foreground="#F0CA77" FontSize="18" FontWeight="Bold"/>
            </Border>
        </ControlTemplate>
    </Button.Template>
</Button>
<Ellipse x:Name="StatusDot"
'@
Replace-Required 'MainWindow.xaml' '<Ellipse x:Name="StatusDot"' $actions
[xml]$localized=[IO.File]::ReadAllText($view)
