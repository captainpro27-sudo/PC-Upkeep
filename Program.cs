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
 public string Current {get;set;}="—";
 public string Available {get;set;}="—";
}
class Dashboard : Window {
 readonly ObservableCollection<UpdateRow> rows=new();
 readonly TextBlock counts=new(){FontSize=20,Margin=new Thickness(0,0,0,18)};
 bool dark=false;
 readonly Button install=new(){Content="Update selected",Padding=new Thickness(18,12,18,12),Margin=new Thickness(8,0,0,0)};
 readonly ProgressBar progress=new(){Height=6,Visibility=Visibility.Collapsed,Margin=new Thickness(0,8,0,0)};
 readonly ComboBox filter=new(){Width=150,Margin=new Thickness(8,0,0,0),ItemsSource=new[]{"All","App","Driver","Windows"},SelectedIndex=0};
 bool busy=false;
 readonly System.Collections.Generic.List<string> history=new();
 readonly Button scan=new(){Content="Scan for updates",Padding=new Thickness(24,12,24,12),FontSize=16,Background=new SolidColorBrush(Color.FromRgb(0,95,184)),Foreground=Brushes.White,BorderThickness=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Left};
 readonly TextBlock status=new(){Text="Ready to scan",FontSize=15,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,16,0,16)};
 readonly DataGrid grid=new(){AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,HeadersVisibility=DataGridHeadersVisibility.Column,RowHeight=42,HorizontalGridLinesBrush=new SolidColorBrush(Color.FromRgb(225,230,236)),GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,Background=Brushes.White,BorderThickness=new Thickness(0),FontSize=14};
 public Dashboard(){
 Title="PC Upkeep 0.5"; Width=1000; Height=680; MinWidth=850; MinHeight=420; FontFamily=new FontFamily("Segoe UI"); Background=new SolidColorBrush(Color.FromRgb(245,247,250));
 var root=new DockPanel{Margin=new Thickness(28)}; Content=root;
 var header=new StackPanel(); DockPanel.SetDock(header,Dock.Top); root.Children.Add(header);
 header.Children.Add(new TextBlock{Text="PC Upkeep",FontSize=34,FontWeight=FontWeights.SemiBold});
 header.Children.Add(new TextBlock{Text="Find available updates for your PC.",FontSize=16,Foreground=Brushes.DimGray,Margin=new Thickness(0,4,0,24)});
 header.Children.Add(counts);
 var actions=new WrapPanel(); header.Children.Add(actions); actions.Children.Add(scan); actions.Children.Add(install); actions.Children.Add(filter);
 var select=new Button{Content="Select visible apps",Padding=new Thickness(12,8,12,8),Margin=new Thickness(8,0,0,0)};
 var clear=new Button{Content="Clear selection",Padding=new Thickness(12,8,12,8),Margin=new Thickness(8,0,0,0)};
 actions.Children.Add(select);actions.Children.Add(clear);
 select.Click+=(_,_)=>{if(busy)return;foreach(UpdateRow row in grid.Items)if(row.Type=="App")row.Selected=true;grid.Items.Refresh();};
 clear.Click+=(_,_)=>{if(busy)return;foreach(var row in rows)row.Selected=false;grid.Items.Refresh();};
 filter.SelectionChanged+=(_,_)=>{if(grid.ItemsSource!=null)CollectionViewSource.GetDefaultView(rows).Refresh();};
 install.Click+=async (_,_)=>await Install();
 header.Children.Add(progress);header.Children.Add(status);
 var footer=new WrapPanel{Margin=new Thickness(0,16,0,0)}; DockPanel.SetDock(footer,Dock.Bottom); root.Children.Add(footer);
 AddLink(footer,"Windows Update","ms-settings:windowsupdate"); AddLink(footer,"Optional drivers","ms-settings:windowsupdate-optionalupdates"); AddLink(footer,"Microsoft Store","ms-windows-store://downloadsandupdates");
 grid.Columns.Add(new DataGridCheckBoxColumn{Header="Select",Binding=new Binding("Selected"){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged},Width=65});
 Col("Name","Name",new DataGridLength(1,DataGridLengthUnitType.Star)); Col("Type","Type",110); Col("Installed","Current",160); Col("Available","Available",160); Col("Status","Result",115);
 var theme=new Button{Content="Light / dark",Padding=new Thickness(12,6,12,6),Margin=new Thickness(8,0,0,0)};footer.Children.Add(theme);theme.Click+=(_,_)=>ApplyTheme(!dark);
 AddLink(footer,"Check PC Upkeep builds","https://github.com/captainpro27-sudo/PC-Upkeep/actions");
 grid.ItemsSource=rows; CollectionViewSource.GetDefaultView(rows).Filter=o=>o is UpdateRow row && (filter.SelectedItem as string=="All"||row.Type==(filter.SelectedItem as string)); root.Children.Add(grid);
 var hist=new Button{Content="Update history",Padding=new Thickness(12,6,12,6)};footer.Children.Add(hist);hist.Click+=(_,_)=>{try{var path=HistoryPath();new Window{Title="Update history",Owner=this,Width=780,Height=450,Content=new TextBox{IsReadOnly=true,Text=System.IO.File.Exists(path)?System.IO.File.ReadAllText(path):"No installation attempts yet.",TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(16)}}.ShowDialog();}catch(Exception e){MessageBox.Show(e.Message);}};
 Closing+=(_,e)=>{if(busy){e.Cancel=true;MessageBox.Show("Please wait for the current operation to finish.");}};
 ApplyTheme(false);
 scan.Click+=async (_,_)=>await Scan(); Loaded+=async (_,_)=>await Scan();
 }
 void ApplyTheme(bool value){
 dark=value; var bg=new SolidColorBrush(value?Color.FromRgb(28,30,34):Color.FromRgb(245,247,250));var surface=new SolidColorBrush(value?Color.FromRgb(40,43,48):Colors.White);var fg=value?Brushes.WhiteSmoke:Brushes.Black;
 Background=bg;Foreground=fg;grid.Background=surface;grid.Foreground=fg;grid.RowBackground=surface;grid.AlternatingRowBackground=new SolidColorBrush(value?Color.FromRgb(48,51,56):Color.FromRgb(249,250,252));grid.HorizontalGridLinesBrush=new SolidColorBrush(value?Color.FromRgb(65,68,72):Color.FromRgb(225,230,236));
 var rowStyle=new Style(typeof(DataGridRow));rowStyle.Setters.Add(new Setter(Control.ForegroundProperty,fg));grid.RowStyle=rowStyle;
 var head=new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader));head.Setters.Add(new Setter(Control.BackgroundProperty,bg));head.Setters.Add(new Setter(Control.ForegroundProperty,fg));head.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8)));grid.ColumnHeaderStyle=head;
 var style=new Style(typeof(Button));style.Setters.Add(new Setter(Control.BackgroundProperty,surface));style.Setters.Add(new Setter(Control.ForegroundProperty,fg));style.Setters.Add(new Setter(Control.BorderBrushProperty,grid.HorizontalGridLinesBrush));
 var template=new ControlTemplate(typeof(Button));var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));border.SetBinding(Border.BackgroundProperty,new Binding("Background"){RelativeSource=RelativeSource.TemplatedParent});border.SetBinding(Border.BorderBrushProperty,new Binding("BorderBrush"){RelativeSource=RelativeSource.TemplatedParent});border.SetValue(Border.BorderThicknessProperty,new Thickness(1));var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);presenter.SetBinding(FrameworkElement.MarginProperty,new Binding("Padding"){RelativeSource=RelativeSource.TemplatedParent});border.AppendChild(presenter);template.VisualTree=border;
 var disabled=new Trigger{Property=UIElement.IsEnabledProperty,Value=false};disabled.Setters.Add(new Setter(UIElement.OpacityProperty,0.45));template.Triggers.Add(disabled);style.Setters.Add(new Setter(Control.TemplateProperty,template));Resources[typeof(Button)]=style;
 }
 void Col(string title,string property,DataGridLength width)=>grid.Columns.Add(new DataGridTextColumn{Header=title,Binding=new Binding(property),Width=width,IsReadOnly=true});
 static void AddLink(Panel panel,string title,string uri){var b=new Button{Content=title,Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,0,8,0)};b.Click+=(_,_)=>{try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}catch(Exception e){MessageBox.Show(e.Message);}};panel.Children.Add(b);}
 static async Task<(int Code,string Output)> Run(string exe,params string[] args){
 try{var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};foreach(var arg in args)info.ArgumentList.Add(arg);
 using var p=Process.Start(info)!;var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(args.Contains("--id")||args.Any(x=>x.Contains("CreateUpdateInstaller"))?120:5));
 try{await p.WaitForExitAsync(timeout.Token);}catch(OperationCanceledException){if(args.Any(x=>x.Contains("CreateUpdateInstaller"))||args.Contains("--id")){await p.WaitForExitAsync();return(p.ExitCode,(await stdout)+"\n"+(await stderr));}p.Kill(true);return(-1,"Timed out");}return(p.ExitCode,(await stdout)+"\n"+(await stderr));}catch(Exception e){return(-1,e.Message);}
 }
 async Task Scan(){
 if(busy)return;busy=true;install.IsEnabled=false;scan.IsEnabled=false;progress.Visibility=Visibility.Visible;progress.IsIndeterminate=true;scan.Content="Scanning…";rows.Clear();status.Text="Checking apps and Windows Update. Nothing will be installed.";
 var warnings=new System.Collections.Generic.List<string>();
 try{
 var a=Run("winget.exe","upgrade","--source","winget","--disable-interactivity");
 var w=Run("powershell.exe","-NoProfile","-NonInteractive","-Command","[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; $ErrorActionPreference='Stop'; $s=New-Object -ComObject Microsoft.Update.Session; $r=$s.CreateUpdateSearcher().Search('IsInstalled=0 and IsHidden=0'); $items=@(foreach($u in $r.Updates){[pscustomobject]@{Name=$u.Title;Id=$u.Identity.UpdateID;Revision=$u.Identity.RevisionNumber;Type=$(if([int]$u.Type -eq 2){'Driver'}else{'Windows'});Available=$(if([int]$u.Type -eq 2){$u.DriverVerDate.ToString('yyyy-MM-dd')}else{'Available'})}}); ConvertTo-Json -InputObject $items -Compress");
 var app=await a;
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
 var win=await w;
 if(win.Code!=0)warnings.Add("Windows and driver scan incomplete. Check Windows Update.");
 else try{foreach(var item in JsonDocument.Parse(win.Output.Trim()).RootElement.EnumerateArray()){rows.Add(new UpdateRow{Name=item.GetProperty("Name").GetString()??"",Id=item.GetProperty("Id").GetString()??"",Revision=item.GetProperty("Revision").GetInt32(),Type=item.GetProperty("Type").GetString()??"",Available=item.GetProperty("Available").GetString()??"—"});}}catch{warnings.Add("Windows update results could not be read.");}
 counts.Text=$"{rows.Count(x=>x.Type=="App")} apps    •    {rows.Count(x=>x.Type=="Driver")} drivers    •    {rows.Count(x=>x.Type=="Windows")} Windows updates";
 status.Text=rows.Count+" available update(s) found."+ (warnings.Count>0?"\n"+string.Join("\n",warnings):"")+" Microsoft Store apps are checked separately. Optional drivers require manual selection.";
 }finally{busy=false;install.IsEnabled=true;scan.IsEnabled=true;scan.Content="Scan for updates";progress.Visibility=Visibility.Collapsed;}
 }

 static string HistoryPath()=>System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PCUpkeep","history.txt");
 async Task Install(){
 if(busy)return;
 grid.CommitEdit(DataGridEditingUnit.Cell,true);grid.CommitEdit(DataGridEditingUnit.Row,true);
 var chosen=rows.Where(x=>x.Selected&&((x.Type=="App"&&Regex.IsMatch(x.Id,@"^[A-Za-z0-9][A-Za-z0-9._+-]+$"))||(x.Type!="App"&&Guid.TryParse(x.Id,out _)))).ToList();
 if(chosen.Count==0){MessageBox.Show("Select at least one update.");return;}
 if(MessageBox.Show("Install these "+chosen.Count+" updates?\n\n"+string.Join("\n",chosen.Select(x=>x.Name))+"\n\nInstallers may request permission or require apps to close. Save your work first.","Confirm updates",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
 if(chosen.Any(x=>x.Type!="App")){
 if(MessageBox.Show("System updates can affect hardware and may require a restart. A restore point will be attempted first. Run PC Upkeep as administrator for system installation. Continue?","System update approval",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
 }
 busy=true;scan.IsEnabled=install.IsEnabled=grid.IsEnabled=filter.IsEnabled=false;progress.Visibility=Visibility.Visible;progress.IsIndeterminate=false;progress.Maximum=chosen.Count;progress.Value=0;
 int ok=0;
 try{
 if(chosen.Any(x=>x.Type!="App")){status.Text="Creating restore point…";var restore=await Run("powershell.exe","-NoProfile","-NonInteractive","-Command","$ErrorActionPreference='Stop'; Checkpoint-Computer -Description 'PC Upkeep before updates' -RestorePointType MODIFY_SETTINGS");if(restore.Code!=0||restore.Output.Contains("WARNING",StringComparison.OrdinalIgnoreCase)){if(MessageBox.Show("A new restore point could not be confirmed. Continue without one?","Restore point",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;}}

 foreach(var item in chosen){
 status.Text="Updating "+item.Name+" ("+(progress.Value+1)+"/"+chosen.Count+")";item.Result="Installing";grid.Items.Refresh();
 var result=item.Type=="App"?await Run("winget.exe","upgrade","--id",item.Id,"--exact","--source","winget","--disable-interactivity"):await InstallSystem(item);
 item.Result=result.Code==0?"Completed":result.Code==3010?"Restart needed":"Failed ("+result.Code+")";if(result.Code==0||result.Code==3010)ok++;item.Selected=false;progress.Value++;grid.Items.Refresh();
 var entry=DateTime.Now.ToString("g")+" | "+item.Name+" | "+item.Result+" | Exit "+result.Code;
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