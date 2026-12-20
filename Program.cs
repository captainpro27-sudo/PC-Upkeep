using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

class Program {
 [STAThread] static void Main() { new Application().Run(new Dashboard()); }
}
class Dashboard : Window {
 readonly TextBox apps = Output(), drivers = Output(), updates = Output();
 readonly Button scan = new() { Content = "Scan now", Padding = new Thickness(18,8,18,8) };
 readonly TextBlock status = new() { Text = "Ready", Margin = new Thickness(0,12,0,12) };
 static TextBox Output() => new() { IsReadOnly=true, TextWrapping=TextWrapping.NoWrap, VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Auto, FontFamily=new FontFamily("Consolas"), FontSize=13 };
 public Dashboard() {
 Title="PC Upkeep • Preview"; Width=1050; Height=720; MinWidth=760; MinHeight=480; Background=new SolidColorBrush(Color.FromRgb(245,247,250));
 var root=new DockPanel { Margin=new Thickness(24) }; Content=root;
 var header=new StackPanel(); DockPanel.SetDock(header,Dock.Top); root.Children.Add(header);
 header.Children.Add(new TextBlock { Text="PC Upkeep", FontSize=32, FontWeight=FontWeights.SemiBold });
 header.Children.Add(new TextBlock { Text="Software, drivers and Windows updates", FontSize=15, Margin=new Thickness(0,4,0,16) });
 var bar=new WrapPanel(); header.Children.Add(bar); bar.Children.Add(scan);
 AddButton(bar,"Review app updates",()=>Open("ms-windows-store://downloadsandupdates"));
 AddButton(bar,"Windows Update",()=>Open("ms-settings:windowsupdate"));
 AddButton(bar,"Optional drivers",()=>Open("ms-settings:windowsupdate-optionalupdates"));
 header.Children.Add(status);
 var tabs=new TabControl(); root.Children.Add(tabs);
 tabs.Items.Add(new TabItem { Header="App updates", Content=apps });
 tabs.Items.Add(new TabItem { Header="Installed drivers", Content=drivers });
 tabs.Items.Add(new TabItem { Header="Windows & driver updates", Content=updates });
 scan.Click+=async (_,_)=>await Scan(); Loaded+=async (_,_)=>await Scan();
 }
 static void AddButton(Panel p,string title,Action action) { var b=new Button { Content=title, Margin=new Thickness(8,0,0,0), Padding=new Thickness(12,8,12,8) }; b.Click+=(_,_)=>action(); p.Children.Add(b); }
 static void Open(string uri) { try { Process.Start(new ProcessStartInfo(uri){UseShellExecute=true}); } catch(Exception e){MessageBox.Show(e.Message);} }
 static async Task<string> Run(string exe, params string[] args) {
 try {
 var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
 foreach(var arg in args)info.ArgumentList.Add(arg);
 using var p=Process.Start(info)!;
 var stdout=p.StandardOutput.ReadToEndAsync(); var stderr=p.StandardError.ReadToEndAsync();
 using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(5));
 try { await p.WaitForExitAsync(timeout.Token); } catch(OperationCanceledException){p.Kill(true);return "Scan timed out.";}
 return (await stdout)+"\n"+(await stderr)+(p.ExitCode==0?"":"\nExit code: "+p.ExitCode);
 } catch(Exception e){return "Scan unavailable: "+e.Message;}
 }
 static Task<string> PS(string s)=>Run("powershell.exe","-NoProfile","-NonInteractive","-Command",s);
 async Task Scan() {
 if(!scan.IsEnabled)return; scan.IsEnabled=false; status.Text="Scanning… No updates will be installed.";
 apps.Text=drivers.Text=updates.Text="Scanning…";
 try {
 var a=Run("winget.exe","upgrade","--disable-interactivity");
 var d=PS("Get-CimInstance Win32_PnPSignedDriver | Sort-Object DeviceName | Format-Table DeviceName,DriverVersion,DriverProviderName -AutoSize | Out-String -Width 220");
 var w=PS("$ErrorActionPreference='Stop'; $s=New-Object -ComObject Microsoft.Update.Session; $r=$s.CreateUpdateSearcher().Search('IsInstalled=0 and IsHidden=0'); if($r.Updates.Count -eq 0){'No updates returned'} else {$r.Updates | Select-Object Title,Type | Format-Table -AutoSize | Out-String -Width 220}");
 apps.Text=await a; drivers.Text=await d; updates.Text=await w;
 status.Text="Scan finished. Review results and use Windows settings to approve updates.";
 } finally {scan.IsEnabled=true;}
 }
}