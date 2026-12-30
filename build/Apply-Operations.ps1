$ErrorActionPreference='Stop'
$src=Join-Path $env:SOURCE_DIR 'src\NetWatch'
foreach($file in 'Operations.cs','Bandwidth.cs','Usage.cs','Workspace.cs'){
    Copy-Item (Join-Path $PSScriptRoot $file) (Join-Path $src $file) -Force
}
function Replace-Required([string]$file,[string]$old,[string]$new){
    $path=Join-Path $src $file
    $value=[IO.File]::ReadAllText($path)
    if(!$value.Contains($old)){throw "Missing marker $old in $file"}
    [IO.File]::WriteAllText($path,$value.Replace($old,$new))
}
Replace-Required 'NetWatch.csproj' '</Project>' '<ItemGroup><Reference Include="System.Printing"/><Reference Include="ReachFramework"/><Compile Include="Operations.cs"/><Compile Include="Bandwidth.cs"/><Compile Include="Usage.cs"/><Compile Include="Workspace.cs"/></ItemGroup></Project>'
Replace-Required 'MainWindow.xaml.cs' 'InitializeComponent();' 'InitializeComponent(); Loaded += (sender,args) => InitializeOperations();'
Replace-Required 'MainWindow.xaml.cs' 'RecordTrafficSnapshot(found);' 'DescribeRates(found); RecordTrafficSnapshot(found); OperationsSnapshot();'
Replace-Required 'MainWindow.xaml.cs' '_routerAutoRefreshTimer.Stop();' '_routerAutoRefreshTimer.Stop(); previousRates.Clear();'
Replace-Required 'Properties\AssemblyInfo.cs' '0.5.15.0' '0.6.6.0'
$tabs=@'
<TabControl x:Name="WorkspaceTabs" Grid.Row="1" TabStripPlacement="Left" Background="#F2F6FC" BorderThickness="0" Margin="0">
    <TabControl.Template>
      <ControlTemplate TargetType="TabControl">
        <Grid Background="{TemplateBinding Background}">
          <Grid.ColumnDefinitions><ColumnDefinition Width="204"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
          <Border Background="#101827" Padding="9,10">
            <ScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" Focusable="False">
              <StackPanel IsItemsHost="True" KeyboardNavigation.DirectionalNavigation="Cycle"/>
            </ScrollViewer>
          </Border>
          <ContentPresenter x:Name="PART_SelectedContentHost" Grid.Column="1" ContentSource="SelectedContent" Margin="6,0"/>
        </Grid>
      </ControlTemplate>
    </TabControl.Template>
    <TabControl.ItemContainerStyle>
      <Style TargetType="TabItem">
        <Setter Property="Foreground" Value="#C1CEDE"/>
        <Setter Property="FontSize" Value="13"/>
        <Setter Property="Template">
          <Setter.Value>
            <ControlTemplate TargetType="TabItem">
              <Border x:Name="Tile" Background="Transparent" CornerRadius="7" Margin="0,1" Padding="0,9">
                <Grid>
                  <Grid.ColumnDefinitions><ColumnDefinition Width="4"/><ColumnDefinition Width="36"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
                  <Border x:Name="Bar" CornerRadius="2" Height="18"/>
                  <TextBlock Grid.Column="1" Text="{Binding Uid,RelativeSource={RelativeSource TemplatedParent}}" FontFamily="Segoe MDL2 Assets" FontSize="15" HorizontalAlignment="Center" VerticalAlignment="Center"/>
                  <TextBlock Grid.Column="2" Text="{Binding Header,RelativeSource={RelativeSource TemplatedParent}}" VerticalAlignment="Center" TextWrapping="Wrap" Margin="0,0,5,0"/>
                </Grid>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Tile" Property="Background" Value="#1B2B43"/></Trigger>
                <Trigger Property="IsSelected" Value="True">
                  <Setter TargetName="Tile" Property="Background" Value="#26364D"/>
                  <Setter TargetName="Bar" Property="Background" Value="#F4CD79"/>
                  <Setter Property="Foreground" Value="#F4CD79"/>
                  <Setter Property="FontWeight" Value="SemiBold"/>
                </Trigger>
                <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Bar" Property="Background" Value="White"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
          </Setter.Value>
        </Setter>
      </Style>
    </TabControl.ItemContainerStyle>
'@
Replace-Required 'MainWindow.xaml' '<TabControl Grid.Row="1" Margin="18">' $tabs
Replace-Required 'MainWindow.xaml' 'Header="Overview"' 'Header="DNS monitor"'
Replace-Required 'MainWindow.xaml' 'Home network visibility' 'Network operations   /   0.6.6'
Replace-Required 'MainWindow.xaml' 'Header="Device status" Binding="{Binding Status}" Width="105"/>' 'Header="Router status" Binding="{Binding Status}" Width="105"/><DataGridTextColumn Header="LAN" Binding="{Binding LanCheck}" Width="110"/><DataGridTextColumn Header="Internet" Binding="{Binding InternetCheck}" Width="90"/>'
$view=Join-Path $src 'MainWindow.xaml'
[IO.File]::WriteAllText($view,[IO.File]::ReadAllText($view).Replace('0.5.15','0.6.6'))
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
  <Viewbox Width="44" Height="44" Margin="0,0,10,-10">
    <Canvas Width="256" Height="256">
      <Rectangle Width="246" Height="246" RadiusX="60" RadiusY="60" Canvas.Left="5" Canvas.Top="5" Stroke="#425773" StrokeThickness="5">
        <Rectangle.Fill><LinearGradientBrush StartPoint="0,0" EndPoint="0.85,1"><GradientStop Color="#28456A" Offset="0"/><GradientStop Color="#081327" Offset="1"/></LinearGradientBrush></Rectangle.Fill>
      </Rectangle>
      <Path Stroke="#F7CB70" StrokeThickness="10" StrokeLineJoin="Round" Fill="#0E2038" Data="M49,157 V77 L128,33 L207,77 V157 Q205,184 128,225 Q51,184 49,157 Z"/>
      <Path Stroke="#F7CB70" StrokeThickness="20" StrokeLineJoin="Round" Data="M89,158 V91 L167,165 V98"/>
      <Ellipse Width="34" Height="34" Canvas.Left="72" Canvas.Top="146" Fill="#83ECDE" Stroke="#0E2038" StrokeThickness="5"/>
      <Ellipse Width="34" Height="34" Canvas.Left="150" Canvas.Top="76" Fill="#83ECDE" Stroke="#0E2038" StrokeThickness="5"/>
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

Replace-Required 'MainWindow.xaml' '<RowDefinition Height="30"/>' '<RowDefinition Height="0"/>'
Replace-Required 'MainWindow.xaml' '<RowDefinition Height="76"/>' '<RowDefinition Height="68"/>'
Replace-Required 'MainWindow.xaml' 'x:Name="HeaderStatus"' 'x:Name="HeaderStatus" MaxWidth="235" TextTrimming="CharacterEllipsis"'
Replace-Required 'MainWindow.xaml' 'Text="Network operations   /   0.6.6"' 'Text="Network operations   /   0.6.6" Margin="54,0,0,0"'

$ico=[Convert]::FromBase64String([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'NetWatch.ico.b64')))
[IO.File]::WriteAllBytes((Join-Path $src 'Assets\NetWatch.ico'),$ico)
[IO.Directory]::CreateDirectory((Join-Path $env:SOURCE_DIR "installer")) | Out-Null
[IO.File]::WriteAllBytes((Join-Path $env:SOURCE_DIR 'installer\NetWatch.ico'),$ico)
$styles=@'
<Window.Resources>
    <Style TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
        <Setter Property="Background" Value="#DCE7F6"/>
        <Setter Property="Foreground" Value="#143050"/>
        <Setter Property="BorderThickness" Value="0"/>
        <Setter Property="Template">
            <Setter.Value>
                <ControlTemplate TargetType="Button">
                    <Border x:Name="Surface" CornerRadius="7" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}" BorderThickness="1" BorderBrush="Transparent">
                        <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Surface" Property="Opacity" Value="0.84"/></Trigger>
                        <Trigger Property="IsPressed" Value="True"><Setter TargetName="Surface" Property="Opacity" Value="0.68"/></Trigger>
                        <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Surface" Property="BorderBrush" Value="#F3B647"/></Trigger>
                        <Trigger Property="IsEnabled" Value="False"><Setter TargetName="Surface" Property="Opacity" Value="0.52"/></Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</Window.Resources>
<Grid>
        <Grid.RowDefinitions>
'@
$raw=[IO.File]::ReadAllText($view)
$raw=([regex]'<Grid>\s*<Grid.RowDefinitions>').Replace($raw,$styles,1)
[IO.File]::WriteAllText($view,$raw)
