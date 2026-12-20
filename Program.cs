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

class Program {
 [STAThread] static void Main() => new Application().Run(new Dashboard());
}
class UpdateRow {
 public bool Selected {get;set;}
 public string Name {get;set;}="";
 public string Type {get;set;}="";
 public string Current {get;set;}="—";
 public string Available {get;set;}="—";
}
class Dashboard : Window {
 readonly ObservableCollection<UpdateRow> rows=new();
 readonly Button scan=new(){Content="Scan for updates",Padding=new Thickness(24,12,24,12),FontSize=16,Background=new SolidColorBrush(Color.FromRgb(0,95,184)),Foreground=Brushes.White,BorderThickness=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Left};
 readonly TextBlock status=new(){Text="Ready to scan",FontSize=15,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,16,0,16)};
 readonly DataGrid grid=new(){AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,HeadersVisibility=DataGridHeadersVisibility.Column,RowHeight=44,GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,Background=Brushes.White,BorderThickness=new Thickness(0),FontSize=14};
 public Dashboard(){
 Title="PC Upkeep 0.3"; Width=1000; Height=680; MinWidth=650; MinHeight=420; FontFamily=new FontFamily("Segoe UI"); Background=new SolidColorBrush(Color.FromRgb(245,247,250));
 var root=new DockPanel{Margin=new Thickness(28)}; Content=root;
 var header=new StackPanel(); DockPanel.SetDock(header,Dock.Top); root.Children.Add(header);
 header.Children.Add(new TextBlock{Text="PC Upkeep",FontSize=34,FontWeight=FontWeights.SemiBold});
 header.Children.Add(new TextBlock{Text="Find available updates for your PC.",FontSize=16,Foreground=Brushes.DimGray,Margin=new Thickness(0,4,0,24)});
 header.Children.Add(scan); header.Children.Add(status);
 var footer=new WrapPanel{Margin=new Thickness(0,16,0,0)}; DockPanel.SetDock(footer,Dock.Bottom); root.Children.Add(footer);
 AddLink(footer,"Windows Update","ms-settings:windowsupdate"); AddLink(footer,"Optional drivers","ms-settings:windowsupdate-optionalupdates"); AddLink(footer,"Microsoft Store","ms-windows-store://downloadsandupdates");
 grid.Columns.Add(new DataGridCheckBoxColumn{Header="Select",Binding=new Binding("Selected"){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged},Width=65});
 Col("Name","Name",new DataGridLength(1,DataGridLengthUnitType.Star)); Col("Type","Type",110); Col("Installed","Current",120); Col("Available","Available",120);
 grid.ItemsSource=rows; root.Children.Add(grid);
 scan.Click+=async (_,_)=>await Scan(); Loaded+=async (_,_)=>await Scan();
 }
 void Col(string title,string property,DataGridLength width)=>grid.Columns.Add(new DataGridTextColumn{Header=title,Binding=new Binding(property),Width=width,IsReadOnly=true});
 static void AddLink(Panel panel,string title,string uri){var b=new Button{Content=title,Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,0,8,0)};b.Click+=(_,_)=>{try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}catch(Exception e){MessageBox.Show(e.Message);}};panel.Children.Add(b);}
 static async Task<(int Code,string Output)> Run(string exe,params string[] args){
 try{var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};foreach(var arg in args)info.ArgumentList.Add(arg);
 using var p=Process.Start(info)!;var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(5));
 try{await p.WaitForExitAsync(timeout.Token);}catch(OperationCanceledException){p.Kill(true);return(-1,"Timed out");}return(p.ExitCode,(await stdout)+"\n"+(await stderr));}catch(Exception e){return(-1,e.Message);}
 }
 async Task Scan(){
 if(!scan.IsEnabled)return;scan.IsEnabled=false;scan.Content="Scanning…";rows.Clear();status.Text="Checking apps and Windows Update. Nothing will be installed.";
 var warnings=new System.Collections.Generic.List<string>();
 try{
 var a=Run("winget.exe","upgrade","--source","winget","--disable-interactivity");
 var w=Run("powershell.exe","-NoProfile","-NonInteractive","-Command","[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; $ErrorActionPreference='Stop'; $s=New-Object -ComObject Microsoft.Update.Session; $r=$s.CreateUpdateSearcher().Search('IsInstalled=0 and IsHidden=0'); $items=@(foreach($u in $r.Updates){[pscustomobject]@{Name=$u.Title;Type=$(if([int]$u.Type -eq 2){'Driver'}else{'Windows'});Available=$(if([int]$u.Type -eq 2){[string]$u.DriverVerDate}else{'Available'})}}); ConvertTo-Json -InputObject $items -Compress");
 var app=await a;
 if(app.Code!=0)warnings.Add("App scan incomplete. Open Terminal and run winget upgrade --source winget to review any source prompts.");
 else {
 var lines=Regex.Replace(app.Output,@"\x1B\[[0-?]*[ -/]*[@-~]","").Split('\n');
 int id=-1,ver=-1,avail=-1,source=-1;bool found=false;
 foreach(var raw in lines){var line=raw.TrimEnd('\r');if(line.Contains("Name")&&line.Contains("Id")&&line.Contains("Version")&&line.Contains("Available")){id=line.IndexOf("Id",StringComparison.Ordinal);ver=line.IndexOf("Version",StringComparison.Ordinal);avail=line.IndexOf("Available",StringComparison.Ordinal);source=line.IndexOf("Source",StringComparison.Ordinal);found=id>0&&ver>id&&avail>ver;continue;}
 if(!found||line.Length<=avail||line.TrimStart().StartsWith("-"))continue;
 string name=line[..id].Trim(), package=line[id..ver].Trim(), current=line[ver..avail].Trim(), available=line[avail..(source>avail&&source<line.Length?source:line.Length)].Trim();
 if(name.Length>0&&package.Length>0&&current.Length>0&&available.Length>0)rows.Add(new UpdateRow{Name=name,Type="App",Current=current,Available=available});
 }
 if(!found&&!app.Output.Contains("No applicable",StringComparison.OrdinalIgnoreCase)&&!app.Output.Contains("No installed package",StringComparison.OrdinalIgnoreCase))warnings.Add("App results could not be read.");
 }
 var win=await w;
 if(win.Code!=0)warnings.Add("Windows and driver scan incomplete. Check Windows Update.");
 else try{foreach(var item in JsonDocument.Parse(win.Output.Trim()).RootElement.EnumerateArray()){rows.Add(new UpdateRow{Name=item.GetProperty("Name").GetString()??"",Type=item.GetProperty("Type").GetString()??"",Available=item.GetProperty("Available").GetString()??"—"});}}catch{warnings.Add("Windows update results could not be read.");}
 status.Text=rows.Count+" available update(s) found."+ (warnings.Count>0?"\n"+string.Join("\n",warnings):"")+" Microsoft Store apps are checked separately. Selection is for review only.";
 }finally{scan.IsEnabled=true;scan.Content="Scan for updates";}
 }
}