using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Data;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text;
using System.Linq;

class Program {
 [STAThread] static void Main() => new Application().Run(new Dashboard());
}
class UpdateRow {
 public bool Selected {get;set;}
 public int Revision {get;set;}
 public string Id {get;set;}="";
 public string Result {get;set;}="Ready";
 public string Name {get;set;}="";
 public string Type {get;set;}="";
 public string Symbol=>Type=="Driver"?"▣":Type=="Windows"?"⊞":"▦";
 public string Current {get;set;}="—";
 public string Available {get;set;}="—";
}
class Dashboard : Window {
 readonly ObservableCollection<UpdateRow> rows=new();
 readonly System.Collections.Generic.HashSet<string> ignored=new();
 static string IgnoreKey(UpdateRow row)=>row.Type+"|"+row.Id+"|"+row.Available+"|"+row.Revision;
 string IgnorePath()=>System.IO.Path.Combine(AppRoot(),"ignored.txt");
 void SaveIgnored(){try{System.IO.Directory.CreateDirectory(AppRoot());System.IO.File.WriteAllLines(IgnorePath(),ignored);}catch(Exception e){MessageBox.Show(e.Message);}}
 void RefreshIgnored(){CollectionViewSource.GetDefaultView(rows).Refresh();foreach(var pair in totals)pair.Value.Text=rows.Count(x=>x.Type==pair.Key&&!ignored.Contains(IgnoreKey(x))).ToString();healthSummary.Text=rows.Count(x=>!ignored.Contains(IgnoreKey(x)))+" updates available";healthDetail.Text=ignored.Count+" saved ignore rules • Installation requires approval";}

 readonly System.Collections.Generic.Dictionary<string,Button> nav=new();
 readonly System.Collections.Generic.Dictionary<string,TextBlock> totals=new();
 readonly System.Collections.Generic.List<Border> cards=new();
 readonly StackPanel sidebar=new(){Width=180,Margin=new Thickness(0,0,24,0)};
 readonly StackPanel header=new();
 readonly ScrollViewer hardware=new(){Visibility=Visibility.Collapsed,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 readonly StackPanel hardwareCards=new();
 readonly TextBlock hardwareStatus=new(){TextWrapping=TextWrapping.Wrap};
 readonly Button releaseDownload=new(){Content="Install verified update",IsEnabled=false,Padding=new Thickness(12),HorizontalAlignment=HorizontalAlignment.Left};
 string releaseUrl="",releaseDigest="";
 async Task DownloadRelease(){
 if(busy||releaseUrl==""||!Regex.IsMatch(releaseDigest,@"^sha256:[a-fA-F0-9]{64}$"))return;
 if(MessageBox.Show("Download and launch the newer PC Upkeep release? The current version will be retained for rollback.\n\nRelease notes:\n"+(releaseNotes.Length>2500?releaseNotes.Substring(0,2500)+"…":releaseNotes),"Approve download",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
 var target=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PCUpkeep","versions",Guid.NewGuid().ToString("N"));
 busy=true;releaseDownload.IsEnabled=false;var temp=System.IO.Path.Combine(target,"release.zip");
 try{System.IO.Directory.CreateDirectory(target);using var client=new System.Net.Http.HttpClient{Timeout=TimeSpan.FromMinutes(10)};using var response=await client.GetAsync(releaseUrl,System.Net.Http.HttpCompletionOption.ResponseHeadersRead);response.EnsureSuccessStatusCode();using(var input=await response.Content.ReadAsStreamAsync())using(var output=System.IO.File.Create(temp)){var buffer=new byte[65536];long total=0;int n;while((n=await input.ReadAsync(buffer.AsMemory()))>0){await output.WriteAsync(buffer.AsMemory(0,n));total+=n;versionStatus.Text="Downloading "+(total/1048576.0).ToString("F1")+" MB"+(response.Content.Headers.ContentLength is long length?" / "+(length/1048576.0).ToString("F1")+" MB":"");}}
 using(var stream=System.IO.File.OpenRead(temp)){var hash=Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(stream));if(!hash.Equals(releaseDigest.Substring(7),StringComparison.OrdinalIgnoreCase))throw new Exception("Release checksum mismatch.");}
 var folder=System.IO.Path.Combine(target,"app");System.IO.Compression.ZipFile.ExtractToDirectory(temp,folder);var exe=System.IO.Path.Combine(folder,"PCUpkeep.exe");if(!System.IO.File.Exists(exe))throw new Exception("Release executable missing.");System.IO.File.WriteAllText(System.IO.Path.Combine(AppRoot(),"previous.txt"),CurrentExe());MakeShortcuts(exe);Process.Start(new ProcessStartInfo(exe){UseShellExecute=true,WorkingDirectory=folder});busy=false;Close();
 }catch(Exception e){versionStatus.Text="Download failed: "+e.Message;}finally{try{System.IO.File.Delete(temp);}catch{}busy=false;releaseDownload.IsEnabled=true;}
 }
 static string AppRoot()=>System.IO.Path.GetDirectoryName(HistoryPath())!;
 static string CurrentExe()=>Environment.ProcessPath??throw new Exception("Executable path unavailable.");
 static void MakeShortcuts(string exe){
 var shellType=Type.GetTypeFromProgID("WScript.Shell")??throw new Exception("Windows shortcut service unavailable.");
 dynamic shell=Activator.CreateInstance(shellType)!;
 foreach(var folder in new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.Programs)}){
 if(string.IsNullOrWhiteSpace(folder))continue;
 dynamic link=shell.CreateShortcut(System.IO.Path.Combine(folder,"PC Upkeep.lnk"));link.TargetPath=exe;link.WorkingDirectory=System.IO.Path.GetDirectoryName(exe);link.Description="PC Upkeep";link.Save();
 }}
 void CreateShortcuts(){try{MakeShortcuts(CurrentExe());versionStatus.Text="Desktop and Start menu shortcuts created.";}catch(Exception e){versionStatus.Text="Shortcut creation failed: "+e.Message;}}
 void Rollback(){if(busy)return;try{var path=System.IO.Path.Combine(AppRoot(),"previous.txt");var previous=System.IO.File.ReadAllText(path).Trim();if(!System.IO.File.Exists(previous)||!System.IO.Path.GetFileName(previous).Equals("PCUpkeep.exe",StringComparison.OrdinalIgnoreCase)||previous.Equals(CurrentExe(),StringComparison.OrdinalIgnoreCase))throw new Exception("No usable previous version recorded.");if(MessageBox.Show("Launch previous version and repoint shortcuts?","Rollback",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;MakeShortcuts(previous);Process.Start(new ProcessStartInfo(previous){UseShellExecute=true,WorkingDirectory=System.IO.Path.GetDirectoryName(previous)});Close();}catch(Exception e){versionStatus.Text="Rollback unavailable: "+e.Message;}}
 readonly TextBox search=new(){Width=220,Margin=new Thickness(8,0,0,0),Padding=new Thickness(8),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="Filter by update name"};
 readonly TextBlock lastScan=new(){Text="No completed scan this session",Margin=new Thickness(0,0,0,10)};
 string? hardwareCache; DateTime hardwareCachedAt; bool hardwareLoading;
 async Task LoadHardware(){
 if(hardwareLoading)return;
 hardwareLoading=true;
 try{await LoadHardwareCore();}finally{hardwareLoading=false;}
 }
 async Task LoadHardwareCore(){
 hardwareCards.Children.Clear();hardwareStatus.Text="Reading hardware…";hardwareCards.Children.Add(hardwareStatus);
 var result=hardwareCache!=null && DateTime.Now-hardwareCachedAt<TimeSpan.FromMinutes(5)?(Code:0,Output:hardwareCache):await Run("powershell.exe","-NoProfile","-NonInteractive","-Command","[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; $ErrorActionPreference='Stop'; $o=[ordered]@{Processor=@(Get-CimInstance Win32_Processor | ForEach-Object { $_.Name + ' | ' + $_.NumberOfCores + ' cores / ' + $_.NumberOfLogicalProcessors + ' threads' }); Graphics=@(Get-CimInstance Win32_VideoController | ForEach-Object { $_.Name + ' | Driver ' + $_.DriverVersion }); BIOS=@(Get-CimInstance Win32_BIOS | ForEach-Object { $_.SMBIOSBIOSVersion }); RAMModules=@(Get-CimInstance Win32_PhysicalMemory | ForEach-Object { $_.Manufacturer + ' | ' + $_.PartNumber.Trim() + ' | ' + ($_.Capacity/1GB) + ' GiB | ' + $_.ConfiguredClockSpeed + ' MT/s' }); Motherboard=@(Get-CimInstance Win32_BaseBoard | ForEach-Object { $_.Manufacturer + ' ' + $_.Product }); Memory=@(Get-CimInstance Win32_ComputerSystem | ForEach-Object { '{0:N1} GiB' -f ($_.TotalPhysicalMemory/1GB) }); Storage=@(Get-CimInstance Win32_DiskDrive | ForEach-Object { $_.Model + ' | ' + ('{0:N0} GB' -f ($_.Size/1000000000)) + ' | Firmware ' + $_.FirmwareRevision }); Volumes=@(Get-CimInstance Win32_LogicalDisk -Filter \"DriveType=3\" | ForEach-Object { $_.DeviceID + ' | ' + ('{0:N1} GB free of {1:N1} GB' -f ($_.FreeSpace/1000000000),($_.Size/1000000000)) }); Windows=@(Get-CimInstance Win32_OperatingSystem | ForEach-Object { $_.Caption + ' | Build ' + $_.BuildNumber }); Network=@(Get-CimInstance Win32_PnPSignedDriver | Where-Object {$_.DeviceClass -eq 'NET' -and $_.DeviceName -and $_.DeviceName -notmatch '^(WAN Miniport|Microsoft Kernel Debug Network Adapter)'} | ForEach-Object {$_.DeviceName + ' | Driver ' + $_.DriverVersion})}; try { $o['Drive health']=@(Get-PhysicalDisk -ErrorAction Stop | ForEach-Object { $_.FriendlyName + ' | ' + $_.MediaType + ' | Health: ' + $_.HealthStatus + ' | ' + ($_.OperationalStatus -join ', ') }) } catch { $o['Drive health']=@('Health unavailable from Windows Storage provider') }; try { $o['Drive telemetry']=@(Get-PhysicalDisk -ErrorAction Stop | ForEach-Object { $disk=$_; try { $r=Get-StorageReliabilityCounter -PhysicalDisk $disk -ErrorAction Stop; $t=if($null -ne $r.Temperature -and $r.Temperature -gt 0){ [string]$r.Temperature + ' C' }else{'Unavailable'}; $w=if($null -ne $r.Wear -and $r.Wear -ge 0 -and $r.Wear -le 100){ [string]$r.Wear + '% wear reported' }else{'Wear unavailable'}; $disk.FriendlyName + ' | Temperature: ' + $t + ' | ' + $w } catch { $disk.FriendlyName + ' | Telemetry unavailable' } }) } catch { $o['Drive telemetry']=@('Telemetry unavailable') }; ConvertTo-Json -InputObject $o -Compress");
 if(result.Code!=0){hardwareStatus.Text="Hardware information unavailable.";return;}
 try{using var doc=JsonDocument.Parse(result.Output.Trim());hardwareCache=result.Output;hardwareCachedAt=DateTime.Now;hardwareCards.Children.Clear();foreach(var prop in doc.RootElement.EnumerateObject()){var panel=new StackPanel();panel.Children.Add(new TextBlock{Text=prop.Name,FontSize=20,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8)});foreach(var item in prop.Value.EnumerateArray()){var line=item.GetString()??"";panel.Children.Add(new TextBlock{Text=FormatHardware(line),Foreground=prop.Name=="Drive health"?(line.Contains("Health: Healthy")?Brushes.SeaGreen:line.Contains("Health: Unhealthy")?Brushes.OrangeRed:Brushes.DarkOrange):(dark?Brushes.WhiteSmoke:Brushes.Black),FontSize=15,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,3)});if(prop.Name=="Volumes"){var m=Regex.Match(line,@"([\d.,]+) GB free of ([\d.,]+) GB");if(m.Success&&double.TryParse(m.Groups[1].Value,out var free)&&double.TryParse(m.Groups[2].Value,out var size)&&size>0){var used=Math.Clamp(100*(1-free/size),0,100);panel.Children.Add(new ProgressBar{Minimum=0,Maximum=100,Value=used,Height=9,Margin=new Thickness(0,4,0,4),Background=new SolidColorBrush(dark?Color.FromRgb(62,65,70):Color.FromRgb(225,230,236)),Foreground=used>=90?Brushes.OrangeRed:used>=80?Brushes.DarkOrange:Brushes.DodgerBlue});panel.Children.Add(new TextBlock{Text=$"{used:F0}% used",Margin=new Thickness(0,0,0,12)});}}}if(prop.Name=="Graphics"){var names=prop.Value.GetRawText();if(names.Contains("NVIDIA",StringComparison.OrdinalIgnoreCase))AddLink(panel,"NVIDIA driver checker","https://www.nvidia.com/Download/index.aspx");if(names.Contains("AMD",StringComparison.OrdinalIgnoreCase)||names.Contains("Radeon",StringComparison.OrdinalIgnoreCase))AddLink(panel,"AMD driver checker","https://www.amd.com/en/support/download/drivers.html");if(names.Contains("Intel",StringComparison.OrdinalIgnoreCase))AddLink(panel,"Intel graphics drivers","https://www.intel.com/content/www/us/en/support/detect.html");}if(prop.Name=="Network"&&prop.Value.GetRawText().Contains("Intel",StringComparison.OrdinalIgnoreCase))AddLink(panel,"Intel driver assistant","https://www.intel.com/content/www/us/en/support/detect.html");if(prop.Name=="Network"&&prop.Value.GetRawText().Contains("TP-Link",StringComparison.OrdinalIgnoreCase))AddLink(panel,"TP-Link support","https://www.tp-link.com/support/download/");if(prop.Name=="Motherboard"&&prop.Value.GetRawText().Contains("ASRock",StringComparison.OrdinalIgnoreCase))AddLink(panel,"ASRock support","https://www.asrock.com/support/");hardwareCards.Children.Add(new Border{CornerRadius=new CornerRadius(10),Background=new SolidColorBrush(dark?Color.FromRgb(40,43,48):Colors.White),Padding=new Thickness(16),Margin=new Thickness(0,0,12,12),Child=panel});}}catch{hardwareCards.Children.Clear();hardwareStatus.Text="Hardware results could not be read.";hardwareCards.Children.Add(hardwareStatus);}
 }
 readonly StackPanel settings=new(){Visibility=Visibility.Collapsed};
 readonly TextBox historyPage=new(){Visibility=Visibility.Collapsed,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(12)};
 readonly TextBlock pageTitle=new(){Text="Overview",FontSize=32,FontWeight=FontWeights.SemiBold};
 readonly TextBlock subtitle=new(){Text="Keep your PC up to date.",FontSize=16,Margin=new Thickness(0,4,0,20)};
 readonly TextBlock versionStatus=new(){Text="Version 0.17",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,12)};
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
 static string ThemePath()=>System.IO.Path.Combine(System.IO.Path.GetDirectoryName(HistoryPath())!,"theme.txt");
 void SaveTheme(){try{System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ThemePath())!);System.IO.File.WriteAllText(ThemePath(),themeMode);}catch{versionStatus.Text="Theme preference could not be saved.";}}
 bool ReadTheme(){try{themeMode=System.IO.File.ReadAllText(ThemePath()).Trim();}catch{themeMode="system";}return themeMode=="dark"||(themeMode=="system"&&SystemDark());}
 void Navigate(string page){
 if(busy)return;
 grid.CommitEdit(DataGridEditingUnit.Cell,true);grid.CommitEdit(DataGridEditingUnit.Row,true);
 pageTitle.Text=page; HighlightNav();bool updates=page!="History"&&page!="Settings"&&page!="PC information";
 header.Visibility=updates?Visibility.Visible:Visibility.Collapsed;grid.Visibility=updates?Visibility.Visible:Visibility.Collapsed;
 settings.Visibility=page=="Settings"?Visibility.Visible:Visibility.Collapsed;historyPage.Visibility=page=="History"?Visibility.Visible:Visibility.Collapsed;
 if(updates){filter.SelectedItem=page=="Apps"?"App":page=="Store"?"Store":page=="Drivers"?"Driver":page=="Windows"?"Windows":"All";CollectionViewSource.GetDefaultView(rows).Refresh();}
 hardware.Visibility=page=="PC information"?Visibility.Visible:Visibility.Collapsed;if(page=="PC information")_=LoadHardware();
 if(page=="History"){try{historyPage.Text=System.IO.File.Exists(HistoryPath())?System.IO.File.ReadAllText(HistoryPath()):"No installation attempts yet.";}catch(Exception e){historyPage.Text=e.Message;}}
 }
 async Task CheckVersion(){
 if(busy)return;releaseDownload.IsEnabled=false;releaseUrl=releaseDigest=releaseNotes="";versionStatus.Text="Checking GitHub…";
 try{using var client=new System.Net.Http.HttpClient(){Timeout=TimeSpan.FromSeconds(15)};client.DefaultRequestHeaders.UserAgent.ParseAdd("PCUpkeep/0.17");var json=await client.GetStringAsync("https://api.github.com/repos/captainpro27-sudo/PC-Upkeep/releases/latest");using var doc=JsonDocument.Parse(json);releaseNotes=doc.RootElement.TryGetProperty("body",out var notes)?notes.GetString()??"":"";var tag=doc.RootElement.GetProperty("tag_name").GetString()??"";versionStatus.Text=Version.TryParse(tag.TrimStart('v','V'),out var v)?(v>new Version(0,17)?"New release available: "+tag:"You are up to date with published releases."):"Latest release: "+tag;if(Version.TryParse(tag.TrimStart('v','V'),out var newer)&&newer>new Version(0,17)){foreach(var asset in doc.RootElement.GetProperty("assets").EnumerateArray()){if(asset.GetProperty("name").GetString()!="PC-Upkeep-win-x64.zip")continue;var url=asset.GetProperty("browser_download_url").GetString()??"";if(!url.StartsWith("https://github.com/captainpro27-sudo/PC-Upkeep/releases/download/",StringComparison.Ordinal))continue;if(asset.TryGetProperty("digest",out var digest)){releaseDigest=digest.GetString()??"";releaseUrl=url;releaseDownload.IsEnabled=Regex.IsMatch(releaseDigest,@"^sha256:[a-fA-F0-9]{64}$");}break;}}}catch(System.Net.Http.HttpRequestException e) when(e.StatusCode==System.Net.HttpStatusCode.NotFound){versionStatus.Text="No formal GitHub releases yet. Use View builds for previews.";}catch{versionStatus.Text="Version check unavailable. Try again later.";}
 }
 readonly TextBlock counts=new(){FontSize=20,Margin=new Thickness(0,0,0,18)};
 bool dark=false;
 string themeMode="system";
 string releaseNotes="";
 readonly TextBlock healthSummary=new(){FontSize=19,FontWeight=FontWeights.SemiBold,Text="Checking update status…",TextWrapping=TextWrapping.Wrap};
 readonly TextBlock healthDetail=new(){Text="No completed scan yet",Margin=new Thickness(0,5,0,0),TextWrapping=TextWrapping.Wrap};
 readonly TextBlock liveUsage=new(){Text="Live CPU and memory: waiting for sample",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)};
 readonly CheckBox restoreApps=new(){Content="Attempt a restore point before app-only updates",Margin=new Thickness(0,8,0,8)};
 readonly CheckBox notifyUpdates=new(){Content="Show update summary after startup scan",Margin=new Thickness(0,8,0,8)};
 bool startupScan=true;
 static bool SystemDark(){try{return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;}catch{return false;}}
 void SetTheme(string mode){themeMode=mode;ApplyTheme(mode=="dark"||(mode=="system"&&SystemDark()));SaveTheme();}
 void SaveOptions(){try{System.IO.Directory.CreateDirectory(AppRoot());System.IO.File.WriteAllText(System.IO.Path.Combine(AppRoot(),"options.txt"),(restoreApps.IsChecked==true?"1":"0")+"|"+(notifyUpdates.IsChecked==true?"1":"0"));}catch{}}
 readonly ProgressBar cpuBar=new(){Height=7,Maximum=100};
 readonly ProgressBar ramBar=new(){Height=7,Maximum=100};
 readonly TextBlock cpuLabel=new(){Text="CPU —"},ramLabel=new(){Text="Memory —"},gpuLabel=new(){Text="GPU —",TextWrapping=TextWrapping.Wrap};
 readonly System.Windows.Shapes.Polyline cpuGraph=new(){Stroke=Brushes.DodgerBlue,StrokeThickness=2};
 readonly System.Collections.Generic.Queue<double> samples=new(), ramSamples=new(), gpuSamples=new();
 readonly System.Windows.Shapes.Polyline ramGraph=new(){Stroke=Brushes.MediumSeaGreen,StrokeThickness=2},gpuGraph=new(){Stroke=Brushes.MediumPurple,StrokeThickness=2};
 readonly ProgressBar gpuBar=new(){Height=7,Maximum=100},vramBar=new(){Height=7,Maximum=100};
 static Canvas Graph(System.Windows.Shapes.Polyline line){var c=new Canvas{Width=180,Height=32,ClipToBounds=true,HorizontalAlignment=HorizontalAlignment.Left};c.Children.Add(line);return c;}
 static void Plot(System.Collections.Generic.Queue<double> q,System.Windows.Shapes.Polyline line,double v){q.Enqueue(Math.Clamp(v,0,100));while(q.Count>30)q.Dequeue();line.Points=new PointCollection(q.Select((n,i)=>new Point(i*6,30-n*0.28)));if(q.Count==1)line.Points.Add(new Point(6,30-v*0.28));}

 bool sampling;
 async Task SampleUsage(){
 if(busy||sampling)return;sampling=true;
 try{
 var gpuTask=Run("nvidia-smi.exe","--query-gpu=name,utilization.gpu,temperature.gpu,memory.used,memory.total","--format=csv,noheader,nounits");
 var r=await Run("powershell.exe","-NoProfile","-NonInteractive","-Command","$c=Get-CimInstance Win32_Processor; $o=Get-CimInstance Win32_OperatingSystem; if($o.TotalVisibleMemorySize -gt 0){ [string][math]::Round(($c | Measure-Object LoadPercentage -Average).Average)+'|'+[math]::Round(100*(1-$o.FreePhysicalMemory/$o.TotalVisibleMemorySize))+'|'+[math]::Round($o.FreePhysicalMemory/1MB,1) }");
 var parts=r.Output.Trim().Split('|');
 if(r.Code==0&&parts.Length==3&&double.TryParse(parts[0],out var cpu)&&double.TryParse(parts[1],out var ram)){
 cpuBar.Value=cpu;ramBar.Value=ram;cpuLabel.Text=$"CPU {cpu:F0}%";ramLabel.Text=$"Memory {ram:F0}% • {parts[2]} GiB available";Plot(samples,cpuGraph,cpu);Plot(ramSamples,ramGraph,ram);
 }else{cpuLabel.Text="CPU unavailable";ramLabel.Text="Memory unavailable";cpuBar.Value=ramBar.Value=0;samples.Clear();cpuGraph.Points.Clear();ramSamples.Clear();ramGraph.Points.Clear();}
 var g=await gpuTask;var lines=g.Output.Trim().Split('\n');var descriptions=new System.Collections.Generic.List<string>();foreach(var line in lines){var fields=line.Split(',').Select(x=>x.Trim()).ToArray();if(fields.Length==5)descriptions.Add(fields[0]+" • "+fields[1]+"% • "+fields[2]+" °C • VRAM "+fields[3]+" / "+fields[4]+" MiB");}gpuBar.Visibility=vramBar.Visibility=Visibility.Collapsed; if(g.Code==0&&descriptions.Count>0){var f=lines[0].Split(',').Select(x=>x.Trim()).ToArray();if(f.Length==5&&double.TryParse(f[1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var usage)&&double.TryParse(f[3],out var used)&&double.TryParse(f[4],out var total)&&total>0){gpuBar.Visibility=vramBar.Visibility=Visibility.Visible;gpuBar.Value=usage;vramBar.Value=100*used/total;Plot(gpuSamples,gpuGraph,usage);}}else{gpuSamples.Clear();gpuGraph.Points.Clear();}gpuLabel.Text=g.Code==0&&descriptions.Count>0?string.Join("\n",descriptions):"GPU telemetry unavailable (NVIDIA utility required)";
 }finally{sampling=false;}
 }
 Border MetricCard(params UIElement[] elements){var panel=new StackPanel();foreach(var e in elements){panel.Children.Add(e);if(e is FrameworkElement f)f.Margin=new Thickness(0,0,0,4);}var card=new Border{CornerRadius=new CornerRadius(9),Padding=new Thickness(12),Margin=new Thickness(0,0,10,0),Child=panel};cards.Add(card);return card;}
 void GroupSettings(){var children=settings.Children.Cast<UIElement>().ToArray();settings.Children.Clear();StackPanel? group=null;foreach(var child in children){if(child is TextBlock t&&t.FontSize==20){group=new StackPanel();t.Margin=new Thickness(0,0,0,10);var card=new Border{CornerRadius=new CornerRadius(10),Padding=new Thickness(16),Margin=new Thickness(0,0,12,12),Child=group};cards.Add(card);settings.Children.Add(card);}if(group!=null){group.Children.Add(child);if(child is Button button)button.Margin=new Thickness(0,3,0,3);}}}

 readonly Button install=new(){Content="Update selected",Padding=new Thickness(18,12,18,12),Margin=new Thickness(8,0,0,0)};
 readonly ProgressBar progress=new(){Height=6,Visibility=Visibility.Collapsed,Margin=new Thickness(0,8,0,0)};
 readonly ComboBox filter=new(){Width=150,Margin=new Thickness(8,0,0,0),ItemsSource=new[]{"All","App","Store","Driver","Windows"},SelectedIndex=0};
 bool busy=false;
 readonly System.Collections.Generic.List<string> history=new();
 readonly Button scan=new(){Content="Scan for updates",Padding=new Thickness(24,12,24,12),FontSize=16,Background=new SolidColorBrush(Color.FromRgb(0,95,184)),Foreground=Brushes.White,BorderThickness=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Left};
 readonly TextBlock status=new(){Text="Ready to scan",FontSize=15,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)};
 readonly DataGrid grid=new(){AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,HeadersVisibility=DataGridHeadersVisibility.Column,RowHeight=36,HorizontalGridLinesBrush=new SolidColorBrush(Color.FromRgb(225,230,236)),GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,Background=Brushes.White,BorderThickness=new Thickness(0),FontSize=15};
 public Dashboard(){
 Title="PC Upkeep 0.17"; Width=1200; Height=760; MinWidth=950; MinHeight=420; FontFamily=new FontFamily("Segoe UI"); Background=new SolidColorBrush(Color.FromRgb(245,247,250));
 var shell=new DockPanel{Margin=new Thickness(24)};Content=shell;DockPanel.SetDock(sidebar,Dock.Left);shell.Children.Add(sidebar);
 sidebar.Children.Add(new TextBlock{Text="PC Upkeep",FontSize=23,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,24)});
 foreach(var page in new[]{"Overview","Apps","Store","Drivers","Windows","PC information","History","Settings"}){var b=new Button{Content=NavLabel(page),Padding=new Thickness(12),Margin=new Thickness(0,0,0,8),HorizontalContentAlignment=HorizontalAlignment.Left};b.Click+=(_,_)=>Navigate(page);nav[page]=b;sidebar.Children.Add(b);}
 var root=new DockPanel();shell.Children.Add(root);
 var heading=new StackPanel();heading.Children.Add(pageTitle);heading.Children.Add(subtitle);DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
 DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
 var summary=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Margin=new Thickness(0,0,0,16)};
 foreach(var kind in new[]{"App","Store","Driver","Windows"}){var number=new TextBlock{Text="—",FontSize=25,FontWeight=FontWeights.SemiBold};totals[kind]=number;var panel=new StackPanel();panel.Children.Add(number);panel.Children.Add(new TextBlock{Text=kind=="Windows"?"Windows updates":kind+" updates",FontSize=14});var card=new Border{CornerRadius=new CornerRadius(10),Padding=new Thickness(12),Margin=new Thickness(0,0,10,0),Child=panel};cards.Add(card);card.Cursor=System.Windows.Input.Cursors.Hand;card.MouseLeftButtonUp+=(_,_)=>Navigate(kind=="App"?"Apps":kind=="Driver"?"Drivers":kind);summary.Children.Add(card);}var healthPanel=new StackPanel();healthPanel.Children.Add(healthSummary);healthPanel.Children.Add(healthDetail);var healthCard=new Border{CornerRadius=new CornerRadius(12),Padding=new Thickness(16),Margin=new Thickness(0,0,0,12),Child=healthPanel};cards.Add(healthCard);header.Children.Add(healthCard);header.Children.Add(summary);var metrics=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,0,0,8)};var graphCanvas=new Canvas{Width=180,Height=30,ClipToBounds=true,HorizontalAlignment=HorizontalAlignment.Left};graphCanvas.Children.Add(cpuGraph);metrics.Children.Add(MetricCard(cpuLabel,cpuBar,graphCanvas));metrics.Children.Add(MetricCard(ramLabel,ramBar,Graph(ramGraph)));metrics.Children.Add(MetricCard(gpuLabel,gpuBar,new TextBlock{Text="VRAM"},vramBar,Graph(gpuGraph)));header.Children.Add(metrics);header.Children.Add(lastScan);
 var actions=new WrapPanel(); header.Children.Add(actions); actions.Children.Add(scan); actions.Children.Add(install); filter.Visibility=Visibility.Collapsed;
 var select=new Button{Content="Select visible apps",Padding=new Thickness(12,8,12,8),Margin=new Thickness(8,0,0,0)};
 var clear=new Button{Content="Clear selection",Padding=new Thickness(12,8,12,8),Margin=new Thickness(8,0,0,0)};
 actions.Children.Add(select);actions.Children.Add(clear);actions.Children.Add(new TextBlock{Text="Search:",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0)});actions.Children.Add(search);var clearSearch=new Button{Content="×",Padding=new Thickness(10,5,10,5),ToolTip="Clear search"};clearSearch.Click+=(_,_)=>search.Clear();actions.Children.Add(clearSearch);search.TextChanged+=(_,_)=>{if(!busy&&grid.ItemsSource!=null)CollectionViewSource.GetDefaultView(rows).Refresh();};
 select.Click+=(_,_)=>{if(busy)return;foreach(UpdateRow row in grid.Items)if(row.Type=="App")row.Selected=true;grid.Items.Refresh();};
 clear.Click+=(_,_)=>{if(busy)return;foreach(var row in rows)row.Selected=false;grid.Items.Refresh();};
 filter.SelectionChanged+=(_,_)=>{if(grid.ItemsSource!=null)CollectionViewSource.GetDefaultView(rows).Refresh();};
 install.Click+=async (_,_)=>await Install();
 header.Children.Add(progress);header.Children.Add(status);
 var footer=new WrapPanel{Margin=new Thickness(0,16,0,0)}; DockPanel.SetDock(footer,Dock.Bottom); root.Children.Add(footer);
 AddLink(footer,"Windows Update","ms-settings:windowsupdate"); AddLink(footer,"Optional drivers","ms-settings:windowsupdate-optionalupdates"); AddLink(footer,"Microsoft Store","ms-windows-store://downloadsandupdates");
 grid.Columns.Add(new DataGridCheckBoxColumn{Header="Select",Binding=new Binding("Selected"){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged},Width=65});
  Col("","Symbol",34); Col("Name","Name",new DataGridLength(1,DataGridLengthUnitType.Star)); Col("Type","Type",110); Col("Installed","Current",160); Col("Available","Available",160); Col("Status","Result",115);
 var actionFactory=new FrameworkElementFactory(typeof(Button));actionFactory.SetValue(ContentControl.ContentProperty,"Update");actionFactory.SetValue(Control.PaddingProperty,new Thickness(8,4,8,4));var actionStyle=new Style(typeof(Button));var hide=new DataTrigger{Binding=new Binding("Type"),Value="App"};actionStyle.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Collapsed));hide.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Visible));actionStyle.Triggers.Add(hide);actionFactory.SetResourceReference(FrameworkElement.StyleProperty,"RowActionStyle");actionFactory.AddHandler(Button.ClickEvent,new RoutedEventHandler(async (sender,e)=>{if(sender is Button b&&b.DataContext is UpdateRow row&&row.Type=="App")await Install(row);}));grid.Columns.Add(new DataGridTemplateColumn{Header="Action",Width=90,CellTemplate=new DataTemplate{VisualTree=actionFactory},IsReadOnly=true});
 
 try{if(System.IO.File.Exists(IgnorePath()))ignored.UnionWith(System.IO.File.ReadAllLines(IgnorePath()));}catch{} var menu=new ContextMenu();var ignoreItem=new MenuItem{Header="Ignore selected update version"};ignoreItem.Click+=(_,_)=>{if(!busy&&grid.SelectedItem is UpdateRow row){row.Selected=false;ignored.Add(IgnoreKey(row));SaveIgnored();RefreshIgnored();}};menu.Items.Add(ignoreItem);grid.ContextMenu=menu;var resetIgnored=new Button{Content="Restore all ignored updates",Padding=new Thickness(10,5,10,5)};resetIgnored.Click+=(_,_)=>{if(!busy){ignored.Clear();SaveIgnored();RefreshIgnored();}};actions.Children.Add(resetIgnored);grid.ItemsSource=rows; CollectionViewSource.GetDefaultView(rows).Filter=o=>o is UpdateRow row && !ignored.Contains(IgnoreKey(row)) && (filter.SelectedItem as string=="All"||row.Type==(filter.SelectedItem as string))&&row.Name.Contains(search.Text,StringComparison.OrdinalIgnoreCase); var pages=new Grid();root.Children.Add(pages);pages.Children.Add(grid);pages.Children.Add(historyPage);var settingsScroll=new ScrollViewer{Content=settings,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};settingsScroll.SetBinding(UIElement.VisibilityProperty,new Binding("Visibility"){Source=settings});pages.Children.Add(settingsScroll);pages.Children.Add(hardware);hardware.Content=hardwareCards;
 settings.Children.Add(new TextBlock{Text="Appearance",FontSize=20,Margin=new Thickness(0,0,0,12)});var themes=new WrapPanel();foreach(var mode in new[]{"system","light","dark"}){var theme=new Button{Content=char.ToUpperInvariant(mode[0])+mode.Substring(1),Padding=new Thickness(16,10,16,10),Margin=new Thickness(0,0,8,0)};theme.Click+=(_,_)=>SetTheme(mode);themes.Children.Add(theme);}settings.Children.Add(themes);settings.Children.Add(new TextBlock{Text="Update preferences",FontSize=20,Margin=new Thickness(0,24,0,8)});settings.Children.Add(restoreApps);settings.Children.Add(notifyUpdates);try{var opts=System.IO.File.ReadAllText(System.IO.Path.Combine(AppRoot(),"options.txt")).Split('|');restoreApps.IsChecked=opts[0]=="1";notifyUpdates.IsChecked=opts.Length>1&&opts[1]=="1";}catch{}restoreApps.Click+=(_,_)=>SaveOptions();notifyUpdates.Click+=(_,_)=>SaveOptions();settings.Children.Add(new TextBlock{Text="PC Upkeep updates",FontSize=20,Margin=new Thickness(0,24,0,0)});settings.Children.Add(versionStatus);var check=new Button{Content="Check for new release",Padding=new Thickness(12),HorizontalAlignment=HorizontalAlignment.Left};settings.Children.Add(check);settings.Children.Add(releaseDownload);var shortcuts=new Button{Content="Create or repair PC Upkeep shortcuts",Padding=new Thickness(12),HorizontalAlignment=HorizontalAlignment.Left};shortcuts.Click+=(_,_)=>CreateShortcuts();settings.Children.Add(shortcuts);var rollback=new Button{Content="Launch previous version",Padding=new Thickness(12),HorizontalAlignment=HorizontalAlignment.Left};rollback.Click+=(_,_)=>Rollback();settings.Children.Add(rollback);releaseDownload.Click+=async (_,_)=>await DownloadRelease();check.Click+=async (_,_)=>await CheckVersion();AddLink(settings,"View preview builds","https://github.com/captainpro27-sudo/PC-Upkeep/actions");AddLink(settings,"Download latest published release","https://github.com/captainpro27-sudo/PC-Upkeep/releases/latest");settings.Children.Add(new TextBlock{Text="Manufacturer resources",FontSize=20,Margin=new Thickness(0,24,0,8)});AddLink(settings,"NVIDIA official drivers","https://www.nvidia.com/Download/index.aspx");AddLink(settings,"AMD official drivers","https://www.amd.com/en/support/download/drivers.html");AddLink(settings,"Intel official drivers","https://www.intel.com/content/www/us/en/download-center/home.html");AddLink(settings,"Manufacturer driver guidance","https://support.microsoft.com/windows/update-drivers-manually-in-windows-ec62f46c-ff14-c91d-eead-d7126dc1f7b6");
 GroupSettings();
 Closing+=(_,e)=>{if(busy){e.Cancel=true;MessageBox.Show("Please wait for the current operation to finish.");}};
 try{var p=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(ThemePath())!,"window.txt");var a=System.IO.File.ReadAllText(p).Split('|');if(a.Length>=2&&double.TryParse(a[0],out var ww)&&double.TryParse(a[1],out var hh)){Width=Math.Clamp(ww,MinWidth,Math.Max(MinWidth,SystemParameters.WorkArea.Width));Height=Math.Clamp(hh,MinHeight,Math.Max(MinHeight,SystemParameters.WorkArea.Height));if(a.Length>=5){if(double.TryParse(a[2],out var xx)&&double.TryParse(a[3],out var yy)){Left=Math.Clamp(xx,SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenLeft+Math.Max(0,SystemParameters.VirtualScreenWidth-Width));Top=Math.Clamp(yy,SystemParameters.VirtualScreenTop,SystemParameters.VirtualScreenTop+Math.Max(0,SystemParameters.VirtualScreenHeight-Height));}if(a[4]=="Maximized")WindowState=WindowState.Maximized;}}}catch{} Closed+=(_,_)=>{try{System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ThemePath())!);System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(ThemePath())!,"window.txt"),RestoreBounds.Width+"|"+RestoreBounds.Height+"|"+RestoreBounds.Left+"|"+RestoreBounds.Top+"|"+WindowState);}catch{}}; ApplyTheme(ReadTheme()); SourceInitialized+=(_,_)=>ApplyTheme(dark);
 scan.Click+=async (_,_)=>await Scan(); Loaded+=async (_,_)=>{await Scan();await CheckVersion();await SampleUsage();var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};bool sampling=false;timer.Tick+=async (_,_)=>{if(sampling)return;sampling=true;try{if(themeMode=="system"&&dark!=SystemDark())ApplyTheme(SystemDark());await SampleUsage();}finally{sampling=false;}};timer.Start();Closed+=(_,_)=>timer.Stop();};
 }
 static StackPanel NavLabel(string page){var p=new StackPanel{Orientation=Orientation.Horizontal};var glyph=page switch{"Overview"=>"\uE80F","Apps"=>"\uE71D","Store"=>"\uE719","Drivers"=>"\uE950","Windows"=>"\uE7F8","PC information"=>"\uE770","History"=>"\uE81C",_=>"\uE713"};p.Children.Add(new TextBlock{Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),Width=26,VerticalAlignment=VerticalAlignment.Center});p.Children.Add(new TextBlock{Text=page});return p;}
 void HighlightNav(){foreach(var pair in nav){pair.Value.Background=new SolidColorBrush(pair.Key==pageTitle.Text?(dark?Color.FromRgb(48,65,84):Color.FromRgb(219,234,250)):(dark?Color.FromRgb(40,43,48):Colors.White));}}
 void ApplyTheme(bool value){
 dark=value; var bg=new SolidColorBrush(value?Color.FromRgb(28,30,34):Color.FromRgb(245,247,250));var surface=new SolidColorBrush(value?Color.FromRgb(40,43,48):Colors.White);var fg=value?Brushes.WhiteSmoke:Brushes.Black;
 var track=new SolidColorBrush(value?Color.FromRgb(65,69,76):Color.FromRgb(220,225,232));var ps=new Style(typeof(ProgressBar));ps.Setters.Add(new Setter(Control.BackgroundProperty,track));ps.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.DodgerBlue));var pt=new ControlTemplate(typeof(ProgressBar));var pg=new FrameworkElementFactory(typeof(Grid));var tr=new FrameworkElementFactory(typeof(Border),"PART_Track");tr.SetBinding(Border.BackgroundProperty,new Binding("Background"){RelativeSource=RelativeSource.TemplatedParent});tr.SetValue(Border.CornerRadiusProperty,new CornerRadius(3));pg.AppendChild(tr);var ind=new FrameworkElementFactory(typeof(Border),"PART_Indicator");ind.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);ind.SetValue(Border.CornerRadiusProperty,new CornerRadius(3));ind.SetBinding(Border.BackgroundProperty,new Binding("Foreground"){RelativeSource=RelativeSource.TemplatedParent});pg.AppendChild(ind);pt.VisualTree=pg;ps.Setters.Add(new Setter(Control.TemplateProperty,pt));Resources[typeof(ProgressBar)]=ps;
 Background=bg;Foreground=fg;search.Background=surface;search.Foreground=fg;search.CaretBrush=fg;subtitle.Foreground=value?Brushes.LightGray:Brushes.DimGray;historyPage.Background=surface;historyPage.Foreground=fg;hardware.Background=bg;hardware.Foreground=fg;foreach(var child in hardwareCards.Children)if(child is Border hb)hb.Background=surface;try{int flag=value?1:0;var hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;if(hwnd!=IntPtr.Zero)DwmSetWindowAttribute(hwnd,20,ref flag,4);}catch{}grid.Background=surface;grid.Foreground=fg;grid.RowBackground=surface;grid.AlternatingRowBackground=new SolidColorBrush(value?Color.FromRgb(48,51,56):Color.FromRgb(249,250,252));grid.HorizontalGridLinesBrush=new SolidColorBrush(value?Color.FromRgb(65,68,72):Color.FromRgb(225,230,236));
 var rowStyle=new Style(typeof(DataGridRow));rowStyle.Setters.Add(new Setter(Control.ForegroundProperty,fg));grid.RowStyle=rowStyle;
 var head=new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader));head.Setters.Add(new Setter(Control.BackgroundProperty,bg));head.Setters.Add(new Setter(Control.ForegroundProperty,fg));head.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8)));grid.ColumnHeaderStyle=head;
 var style=new Style(typeof(Button));style.Setters.Add(new Setter(Control.BackgroundProperty,surface));style.Setters.Add(new Setter(Control.ForegroundProperty,fg));style.Setters.Add(new Setter(Control.BorderBrushProperty,grid.HorizontalGridLinesBrush));
 var template=new ControlTemplate(typeof(Button));var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));border.SetBinding(Border.BackgroundProperty,new Binding("Background"){RelativeSource=RelativeSource.TemplatedParent});border.SetBinding(Border.BorderBrushProperty,new Binding("BorderBrush"){RelativeSource=RelativeSource.TemplatedParent});border.SetValue(Border.BorderThicknessProperty,new Thickness(1));var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetBinding(FrameworkElement.HorizontalAlignmentProperty,new Binding("HorizontalContentAlignment"){RelativeSource=RelativeSource.TemplatedParent});presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);presenter.SetBinding(FrameworkElement.MarginProperty,new Binding("Padding"){RelativeSource=RelativeSource.TemplatedParent});border.AppendChild(presenter);template.VisualTree=border;
 var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(UIElement.OpacityProperty,0.85));template.Triggers.Add(hover);var disabled=new Trigger{Property=UIElement.IsEnabledProperty,Value=false};disabled.Setters.Add(new Setter(UIElement.OpacityProperty,0.45));template.Triggers.Add(disabled);style.Setters.Add(new Setter(Control.TemplateProperty,template));Resources[typeof(Button)]=style;var rowAction=new Style(typeof(Button),style);rowAction.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Collapsed));var appTrigger=new DataTrigger{Binding=new Binding("Type"),Value="App"};appTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Visible));rowAction.Triggers.Add(appTrigger);Resources["RowActionStyle"]=rowAction;Resources[SystemColors.ControlBrushKey]=surface;Resources[SystemColors.ControlTextBrushKey]=fg;Resources[SystemColors.WindowBrushKey]=bg;Resources[SystemColors.WindowTextBrushKey]=fg;Resources[SystemColors.ScrollBarBrushKey]=surface;foreach(var card in cards)card.Background=surface;HighlightNav();
 }
 void Col(string title,string property,DataGridLength width)=>grid.Columns.Add(new DataGridTextColumn{Header=title,Binding=new Binding(property),Width=width,IsReadOnly=true});
 static string FormatHardware(string value){if(!value.Contains("NVIDIA",StringComparison.OrdinalIgnoreCase))return value;var m=Regex.Match(value,@"Driver \d+\.\d+\.(\d+)\.(\d{4})");if(!m.Success)return value;var digits=m.Groups[1].Value+m.Groups[2].Value;if(digits.Length<5)return value;digits=digits.Substring(digits.Length-5);return value+" (NVIDIA "+digits.Insert(3,".")+")";}
 static void AddLink(Panel panel,string title,string uri){var b=new Button{Content=title,Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,4,8,4),HorizontalAlignment=HorizontalAlignment.Left};b.Click+=(_,_)=>{try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}catch(Exception e){MessageBox.Show(e.Message);}};panel.Children.Add(b);}
 static async Task<(int Code,string Output)> Run(string exe,params string[] args){
 try{var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};foreach(var arg in args)info.ArgumentList.Add(arg);
 using var p=Process.Start(info)!;var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(args.Contains("--id")||args.Any(x=>x.Contains("CreateUpdateInstaller"))?120:5));
 try{await p.WaitForExitAsync(timeout.Token);}catch(OperationCanceledException){if(args.Any(x=>x.Contains("CreateUpdateInstaller"))||args.Contains("--id")){await p.WaitForExitAsync();return(p.ExitCode,(await stdout)+"\n"+(await stderr));}p.Kill(true);return(-1,"Timed out");}return(p.ExitCode,(await stdout)+"\n"+(await stderr));}catch(Exception e){return(-1,e.Message);}
 }
 async Task Scan(){
 if(busy)return;busy=true;install.IsEnabled=false;scan.IsEnabled=false;progress.Visibility=Visibility.Visible;progress.IsIndeterminate=true;scan.Content="Scanning…";rows.Clear();healthSummary.Text="Scanning for updates…";healthDetail.Text="Checking available updates, not overall hardware health.";status.Text="Checking apps and Windows Update. Nothing will be installed.";
 var warnings=new System.Collections.Generic.List<string>();
 try{
 var a=Run("winget.exe","upgrade","--source","winget","--disable-interactivity");
 var store=Run("winget.exe","upgrade","--source","msstore","--disable-interactivity");
 var w=Run("powershell.exe","-NoProfile","-NonInteractive","-Command","[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; $ErrorActionPreference='Stop'; $s=New-Object -ComObject Microsoft.Update.Session; $r=$s.CreateUpdateSearcher().Search('IsInstalled=0 and IsHidden=0'); $items=@(foreach($u in $r.Updates){[pscustomobject]@{Name=$u.Title;Id=$u.Identity.UpdateID;Revision=$u.Identity.RevisionNumber;Type=$(if([int]$u.Type -eq 2){'Driver'}else{'Windows'});Available=$(if([int]$u.Type -eq 2){$u.DriverVerDate.ToString('yyyy-MM-dd')}else{'Available'})}}); ConvertTo-Json -InputObject $items -Compress");
 var app=await a;
 var ms=await store;
 if(app.Code!=0)warnings.Add("App scan incomplete. Open Terminal and run winget upgrade --source winget to review any source prompts.");
 else {
 var lines=Regex.Replace(app.Output,@"\x1B\[[0-?]*[ -/]*[@-~]","").Split('\n');
 int id=-1,ver=-1,avail=-1,source=-1;bool found=false;
 foreach(var raw in lines){var line=raw.TrimEnd('\r');if(line.Contains("Name")&&line.Contains("Id")&&line.Contains("Version")&&line.Contains("Available")){id=line.IndexOf("Id",StringComparison.Ordinal);ver=line.IndexOf("Version",StringComparison.Ordinal);avail=line.IndexOf("Available",StringComparison.Ordinal);source=line.IndexOf("Source",StringComparison.Ordinal);found=id>0&&ver>id&&avail>ver;continue;}
 if(!found||line.Length<=avail||line.TrimStart().StartsWith("-"))continue;
 string name=line[..id].Trim(), package=line[id..ver].Trim(), current=line[ver..avail].Trim(), available=line[avail..(source>avail&&source<line.Length?source:line.Length)].Trim();
 if(name.Length>0&&package.Length>0&&current.Length>0&&available.Length>0)rows.Add(new UpdateRow{Name=name,Id=package,Type="App",Current=current,Available=available});
 }
 if(!found&&!app.Output.Contains("No applicable",StringComparison.OrdinalIgnoreCase)&&!app.Output.Contains("No installed package",StringComparison.OrdinalIgnoreCase))warnings.Add("App results could not be read.");
 }
 if(ms.Code!=0)warnings.Add("Microsoft Store scan unavailable; check Store library or accept source terms in Terminal.");
 else {
 var lines=Regex.Replace(ms.Output,@"\x1B\[[0-?]*[ -/]*[@-~]","").Split('\n');int id=-1,ver=-1,avail=-1,source=-1;bool found=false;
 foreach(var raw in lines){var line=raw.TrimEnd('\r');if(line.Contains("Name")&&line.Contains("Id")&&line.Contains("Version")&&line.Contains("Available")){id=line.IndexOf("Id",StringComparison.Ordinal);ver=line.IndexOf("Version",StringComparison.Ordinal);avail=line.IndexOf("Available",StringComparison.Ordinal);source=line.IndexOf("Source",StringComparison.Ordinal);found=id>0&&ver>id&&avail>ver;continue;}if(!found||line.Length<=avail||line.TrimStart().StartsWith("-"))continue;var name=line[..id].Trim();var package=line[id..ver].Trim();var current=line[ver..avail].Trim();var available=line[avail..(source>avail&&source<line.Length?source:line.Length)].Trim();if(name.Length>0&&Regex.IsMatch(package,@"^[A-Za-z0-9][A-Za-z0-9._+-]+$")&&current.Length>0&&available.Length>0)rows.Add(new UpdateRow{Name=name,Id=package,Type="Store",Current=current,Available=available,Result="Use Store library"});}
 if(!found&&!ms.Output.Contains("No applicable",StringComparison.OrdinalIgnoreCase)&&!ms.Output.Contains("No installed package",StringComparison.OrdinalIgnoreCase))warnings.Add("Store results could not be read.");
 }
 var win=await w;
 if(win.Code!=0)warnings.Add("Windows and driver scan incomplete. Check Windows Update.");
 else try{foreach(var item in JsonDocument.Parse(win.Output.Trim()).RootElement.EnumerateArray()){rows.Add(new UpdateRow{Name=item.GetProperty("Name").GetString()??"",Id=item.GetProperty("Id").GetString()??"",Revision=item.GetProperty("Revision").GetInt32(),Type=item.GetProperty("Type").GetString()??"",Available=DriverLabel(item.GetProperty("Name").GetString()??"",item.GetProperty("Available").GetString()??"—")});}}catch{warnings.Add("Windows update results could not be read.");}
 foreach(var pair in totals)pair.Value.Text=rows.Count(x=>x.Type==pair.Key&&!ignored.Contains(IgnoreKey(x))).ToString();
 counts.Text=$"{rows.Count(x=>x.Type=="App")} apps    •    {rows.Count(x=>x.Type=="Driver")} drivers    •    {rows.Count(x=>x.Type=="Windows")} Windows updates";
 healthSummary.Text=warnings.Count>0?"Scan incomplete":rows.Count(x=>!ignored.Contains(IgnoreKey(x)))==0?"No unignored updates found":rows.Count(x=>!ignored.Contains(IgnoreKey(x)))+" updates available";
 healthDetail.Text=warnings.Count>0?"Some sources could not be checked.":"Update status only • Installation requires your approval";
 if(startupScan){startupScan=false;if(notifyUpdates.IsChecked==true&&rows.Count>0)MessageBox.Show(healthSummary.Text,"PC Upkeep");}
 if(warnings.Count==0)lastScan.Text="Last successful scan: "+DateTime.Now.ToString("g");
 status.Text=rows.Count(x=>!ignored.Contains(IgnoreKey(x)))+" available update(s) shown; "+rows.Count(x=>ignored.Contains(IgnoreKey(x)))+" ignored."+ (warnings.Count>0?"\n"+string.Join("\n",warnings):"")+" Microsoft Store installation uses Store library. Optional drivers require manual selection.";
 }finally{busy=false;install.IsEnabled=true;scan.IsEnabled=true;scan.Content="Scan for updates";progress.Visibility=Visibility.Collapsed;}
 }

 static string DriverLabel(string name,string fallback){var m=Regex.Match(name,@"\b\d+\.\d+\.\d+(?:\.\d+)?\b");return m.Success?m.Value:fallback;}
 static string HistoryPath()=>System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PCUpkeep","history.txt");
 async Task Install(UpdateRow? single=null){
 if(busy)return;
 grid.CommitEdit(DataGridEditingUnit.Cell,true);grid.CommitEdit(DataGridEditingUnit.Row,true);
 var chosen=rows.Where(x=>!ignored.Contains(IgnoreKey(x))&&(single!=null?ReferenceEquals(x,single):x.Selected)&&((x.Type=="App"&&Regex.IsMatch(x.Id,@"^[A-Za-z0-9][A-Za-z0-9._+-]+$"))||((x.Type=="Driver"||x.Type=="Windows")&&Guid.TryParse(x.Id,out _)))).ToList();
 if(chosen.Any(x=>x.Type!="App"&&Regex.IsMatch(x.Name,@"\b(BIOS|firmware|UEFI)\b",RegexOptions.IgnoreCase))){MessageBox.Show("Firmware updates must be reviewed and installed through the manufacturer or Windows settings.");return;}
 if(single==null&&rows.Any(x=>x.Selected&&x.Type=="Store")){MessageBox.Show("Store updates must be installed using Microsoft Store library. Clear those selections before continuing.");return;}
 if(chosen.Count==0){MessageBox.Show("Select at least one update.");return;}
 if(MessageBox.Show("Install these "+chosen.Count+" updates?\n\n"+string.Join("\n",chosen.Select(x=>x.Name))+"\n\nInstallers may request permission or require apps to close. Save your work first.","Confirm updates",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
 if(chosen.Any(x=>x.Type!="App")){
 if(MessageBox.Show("System updates can affect hardware and may require a restart. A restore point will be attempted first. Run PC Upkeep as administrator for system installation. Continue?","System update approval",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
 }
 busy=true;scan.IsEnabled=install.IsEnabled=grid.IsEnabled=filter.IsEnabled=false;progress.Visibility=Visibility.Visible;progress.IsIndeterminate=false;progress.Maximum=chosen.Count;progress.Value=0;
 int ok=0;
 try{
 if(chosen.Any(x=>x.Type!="App")||restoreApps.IsChecked==true){status.Text="Creating restore point…";var restore=await Run("powershell.exe","-NoProfile","-NonInteractive","-Command","$ErrorActionPreference='Stop'; Checkpoint-Computer -Description 'PC Upkeep before updates' -RestorePointType MODIFY_SETTINGS");if(restore.Code!=0||restore.Output.Contains("WARNING",StringComparison.OrdinalIgnoreCase)){if(MessageBox.Show("A new restore point could not be confirmed. Continue without one?","Restore point",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;}}

 foreach(var item in chosen){
 status.Text="Installing (item progress only) "+item.Name+" ("+(progress.Value+1)+"/"+chosen.Count+")";item.Result="Installing";grid.Items.Refresh();
 var result=item.Type=="App"?await Run("winget.exe","upgrade","--id",item.Id,"--exact","--source","winget","--disable-interactivity"):await InstallSystem(item);
 item.Result=result.Code==0?"Completed":result.Code==3010?"Restart needed":"Failed ("+result.Code+")";if(result.Code==0||result.Code==3010)ok++;item.Selected=false;progress.Value++;grid.Items.Refresh();
 var entry=DateTime.Now.ToString("g")+" | "+item.Name+" | "+item.Result+" | Exit "+result.Code+(result.Code!=0&&result.Code!=3010?" | "+result.Output.Trim().Substring(0,Math.Min(1200,result.Output.Trim().Length)):"");
 try{var path=HistoryPath();System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);System.IO.File.AppendAllText(path,entry+Environment.NewLine);}catch{history.Add(entry);}
 }
 }finally{busy=false;scan.IsEnabled=install.IsEnabled=grid.IsEnabled=filter.IsEnabled=true;progress.Visibility=Visibility.Collapsed;}
 MessageBox.Show(ok+" of "+chosen.Count+" update commands completed successfully. Rescan to verify installed versions.","Update results");
 await Scan();
 }

 static Task<(int Code,string Output)> InstallSystem(UpdateRow item){
 var id=Guid.Parse(item.Id).ToString();var rev=item.Revision;
 var command="$ErrorActionPreference='Stop'; $s=New-Object -ComObject Microsoft.Update.Session; $r=$s.CreateUpdateSearcher().Search(\"IsInstalled=0 and IsHidden=0 and UpdateID='"+id+"' and RevisionNumber="+rev+"\"); if($r.Updates.Count -ne 1){throw 'Update no longer available'}; $u=$r.Updates.Item(0); if(-not $u.EulaAccepted){throw 'Update requires license acceptance in Windows Settings'}; if($u.InstallationBehavior.CanRequestUserInput){throw 'Update requires interaction in Windows Settings'}; $c=New-Object -ComObject Microsoft.Update.UpdateColl; [void]$c.Add($u); $d=$s.CreateUpdateDownloader(); $d.Updates=$c; $dr=$d.Download(); if([int]$dr.ResultCode -ne 2){throw 'Download failed'}; $i=$s.CreateUpdateInstaller(); $i.Updates=$c; $i.AllowSourcePrompts=$false; $i.ForceQuiet=$true; $ir=$i.Install(); if([int]$ir.ResultCode -ne 2){throw ('Installation result '+$ir.ResultCode)}; if($ir.RebootRequired){exit 3010}; exit 0";
 return Run("powershell.exe","-NoProfile","-NonInteractive","-Command",command);
 }
}