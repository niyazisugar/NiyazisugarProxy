using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
[assembly:AssemblyVersion("2.1.0.0")]
[assembly:AssemblyFileVersion("2.1.0.0")]
[assembly:AssemblyTitle("NiyaziSUGAR Proxy")]
namespace NeviSocks {
internal static class Program {
    public const string AppVersion="2.1.0";
    [STAThread]static int Main(string[] args) {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try {
            if(args.Length==2&&args[0]=="--connection-test-selftest")return TcpComparisonTests.Run(args[1]);
            if(args.Length==4&&args[0]=="--multi-test")return MultiProxyTests.Run(args[1]=="-"?null:args[1],args[2],args[3]).GetAwaiter().GetResult();
            if(args.Length==6&&args[0]=="--scope-test")return SelfTests.ScopeRun(args[1],Int32.Parse(args[2]),args[3],args[4],args[5]).GetAwaiter().GetResult();
            if(args.Length==2&&args[0]=="--self-test")return SelfTests.Run(args[1]);
            if(args.Length==4&&args[0]=="--apply")return Updates.Apply(args[1],args[2],Int32.Parse(args[3]),false,null)?0:1;
            if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))throw new Exception("NiyazisugarProxy.exe'yi yonetici izniyle ac.");
            bool owned=false;using(var mutex=new Mutex(false,"Local\\NiyazisugarProxy-SingleInstance")){try{owned=mutex.WaitOne(0);}catch(AbandonedMutexException){owned=true;}
                if(!owned){MessageBox.Show("NiyaziSUGAR Proxy zaten acik. Eski uygulamayi kapat.","NiyaziSUGAR Proxy");return 1;}
                try {
                    string ready=null;bool smoke=false;
                    if(args.Length==2&&(args[0]=="--ready"||args[0]=="--smoke")){ready=args[1];smoke=args[0]=="--smoke";}
                    using(var form=new MainForm(ready,smoke)){if(!smoke)form.Shown+=delegate{form.CheckUpdateQuietly();};Application.Run(form);}
                }finally{mutex.ReleaseMutex();}
            }return 0;
        }catch(Exception e){Directory.CreateDirectory(Data.Home);string file=Path.Combine(Data.Home,"baslangic_hatasi-native.txt");File.WriteAllText(file,e.ToString());MessageBox.Show(e.Message+Environment.NewLine+"Hata kaydi: "+file,"NiyaziSUGAR Proxy");return 1;}
    }
}
internal sealed class MainForm:Form {
    readonly ProxyHealthView health=new ProxyHealthView();readonly ToolTip healthTip=new ToolTip();
    readonly Dictionary<string,ProxyTrafficRates> trafficRates=new Dictionary<string,ProxyTrafficRates>();
    readonly Dictionary<string,ProbeReading> latencyCache=new Dictionary<string,ProbeReading>();bool probing;
    sealed class ProbeReading{internal int? Ms;internal DateTime At;}
    readonly ClientTabStrip tabs=new ClientTabStrip();readonly string profileDirectory;bool loadingTab;
    readonly CheckBox appMode=new CheckBox();readonly ComboBox combo=new PremiumComboBox();readonly TextBox game=new TextBox(),logBox=new TextBox();readonly Label status=new Label(),version=new Label();
    Button import,manual,choose,connect,stop,launch,check,install,diagnose;readonly Tunnel tunnel=new Tunnel();readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    Settings settings;UpdateManifest update;bool busy,installClosing,observed,warned;int readLines;
    readonly PictureBox brandMark=new PictureBox();readonly Color panel=Theme.Surface;readonly Label badge=new Label();readonly Button details=new PremiumButton();bool detailsOpen;readonly string ready;readonly bool smoke;
    public MainForm(string readyFile,bool smokeTest,string profilesDirectory=null) {
        profileDirectory=profilesDirectory;
        ready=readyFile;smoke=smokeTest;Text="NiyaziSUGAR Proxy";AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(800,722);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        DoubleBuffered=true;AutoScroll=true;BackColor=Theme.Background;ForeColor=Theme.Text;Font=new Font("Segoe UI",10);
        using(var icon=Assembly.GetExecutingAssembly().GetManifestResourceStream("NeviSocks.Socks.ico"))Icon=new Icon(icon);
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("NeviSocks.Logo.png"))using(var source=Image.FromStream(stream))brandMark.Image=new Bitmap(source);
        brandMark.SizeMode=PictureBoxSizeMode.Zoom;brandMark.AccessibleName="NiyaziSUGAR Proxy logosu";brandMark.SetBounds(26,24,60,60);Controls.Add(brandMark);
        AddText("NiyaziSUGAR Proxy",102,39,370,30,18,Theme.Text,true);
        badge.SetBounds(598,15,174,26);badge.BackColor=Theme.Surface;badge.ForeColor=Theme.Muted;badge.TextAlign=ContentAlignment.MiddleCenter;badge.Text="●  Bağlı değil";Controls.Add(badge);
        health.SetBounds(400,46,372,45);Controls.Add(health);healthTip.SetToolTip(health,"Seçili proxyye TCP bağlantı süresi (oyun içi ping değildir). Oklar, bu proxy üzerinden çalışan clientlerin anlık indirme/yükleme trafiğidir; maksimum internet hızı değildir. Kalite, gecikme ve son bağlantı hatalarına göre hesaplanır.");
        tabs.SetBounds(28,99,744,36);tabs.TabSelected=SwitchClientTab;tabs.TabClosed=CloseClientTab;tabs.AddRequested=AddClientTab;Controls.Add(tabs);
        AddCard(28,140,744,158);AddText("01",48,158,34,28,11,Theme.Lilac,true);
        AddText("Proxy profili",90,157,390,28,12,Theme.Text,true);
        AddText("Kayıtlı bir proxy seç veya yeni bir profil ekle.",90,186,640,23,9,Theme.Muted,false);
        combo.SetBounds(48,225,408,34);combo.DropDownStyle=ComboBoxStyle.DropDownList;combo.FlatStyle=FlatStyle.Flat;combo.BackColor=Theme.Input;combo.ForeColor=Theme.Text;combo.Font=new Font("Segoe UI",11);combo.ItemHeight=26;AddToSurface(combo);
        import=AddButton("Liste yükle",472,221,134,Import);manual=AddButton("+ Proxy ekle",618,221,134,Manual);
        AddCard(28,314,744,178);AddText("02",48,332,34,28,11,Theme.Lilac,true);
        AddText("Oyun dosyası",90,331,390,28,12,Theme.Text,true);
        AddText("Her başlatmada seçili proxyye ayrı bir client bağlanır.",90,360,640,23,9,Theme.Muted,false);
        game.SetBounds(48,401,546,30);StyleInput(game);AddToSurface(game);choose=AddButton("Dosya seç",610,393,142,Choose);
        appMode.Text="Client bazlı çoklu proxy · IPv4 TCP";appMode.SetBounds(48,451,704,24);appMode.BackColor=Theme.Surface;appMode.ForeColor=Theme.Muted;appMode.Font=new Font("Segoe UI",9);AddToSurface(appMode);
        connect=AddButton("Bağlan",28,510,280,async delegate{await Connect();});((PremiumButton)connect).Primary=true;
        stop=AddButton("Durdur",320,510,156,delegate{Stop();});launch=AddButton("Client aç  →",488,510,284,async delegate{await Launch();});
        status.SetBounds(28,570,744,28);status.ForeColor=Theme.Muted;status.Text="Durum: Bağlı değil";status.AutoEllipsis=true;Controls.Add(status);
        AddText("Her sekmede proxy seç → Client aç · + ile yeni sekme ekle",28,601,540,24,9,Theme.Muted,false);
        details.Text="Kayıtları göster  ↓";details.SetBounds(576,599,196,32);details.Click+=delegate{ToggleDetails();};Controls.Add(details);
        logBox.SetBounds(28,644,744,140);logBox.Multiline=true;logBox.ReadOnly=true;logBox.ScrollBars=ScrollBars.Vertical;StyleInput(logBox);logBox.Font=new Font("Consolas",9);logBox.Visible=false;Controls.Add(logBox);
        version.SetBounds(28,668,104,24);version.ForeColor=Theme.Muted;version.Font=new Font("Segoe UI",9);version.Text="Sürüm "+Program.AppVersion;Controls.Add(version);
        diagnose=AddButton("ALPAR2 TCP testi",140,656,198,async delegate{await DiagnoseAlpar();});
        healthTip.SetToolTip(diagnose,"Önce Durdur. Seçili proxyyle ve doğrudan TCP bağlantısını karşılaştırır. Oyun hesabı veya oyun paketi göndermez.");
        check=AddButton("Güncellemeleri denetle",350,656,232,async delegate{await CheckUpdate();});install=AddButton("Güncelle",594,656,178,async delegate{await InstallUpdate();});
        status.TextChanged+=delegate{UpdateBadge();};
        try{settings=Profiles.Load(profileDirectory);}catch{settings=new Settings();logBox.Text="Eski proxy listesi okunamadi; yeniden yukleyebilirsin.";}if(!settings.multiProxyReady){settings.multiProxyReady=true;settings.appMode=true;}ClientTabs.Prepare(settings);LoadClientTab();appMode.Checked=settings.appMode;appMode.CheckedChanged+=delegate{if(!busy)Save();};
        combo.SelectedIndexChanged+=delegate{if(!busy&&!loadingTab)Save();};game.Leave+=delegate{if(!loadingTab&&!busy)Save();};
        timer.Interval=1000;timer.Tick+=delegate{TickLog();RefreshHealth();};timer.Start();SetControls();
        Shown+=delegate {if(ready!=null)File.WriteAllText(ready,Process.GetCurrentProcess().Id+"|"+Program.AppVersion);if(smoke)BeginInvoke(new Action(delegate{
            using(var image=new Bitmap(Width,Height)){DrawToBitmap(image,new Rectangle(0,0,Width,Height));image.Save(ready+".png",System.Drawing.Imaging.ImageFormat.Png);}
            ToggleDetails();using(var image=new Bitmap(Width,Height)){DrawToBitmap(image,new Rectangle(0,0,Width,Height));image.Save(ready+".details.png",System.Drawing.Imaging.ImageFormat.Png);}Close();
        }));};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy&&!installClosing){e.Cancel=true;return;}Save();timer.Stop();tunnel.Stop();};
    }
    void AddText(string text,int x,int y,int w,int h,float size,Color color,bool bold){var label=new Label{Text=text,ForeColor=color,BackColor=y>=140&&y<492?Theme.Surface:Theme.Background,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};label.SetBounds(x,y,w,h);AddToSurface(label);label.BringToFront();}
    void AddToSurface(Control control){foreach(Control item in Controls){var card=item as PremiumCard;if(card!=null&&card.Bounds.Contains(control.Bounds)){control.Location=new Point(control.Left-card.Left,control.Top-card.Top);card.Controls.Add(control);return;}}Controls.Add(control);}
    void AddCard(int x,int y,int w,int h){var card=new PremiumCard();card.SetBounds(x,y,w,h);Controls.Add(card);card.SendToBack();}
    static void StyleInput(TextBox box){box.BackColor=Theme.Input;box.ForeColor=Theme.Text;box.BorderStyle=BorderStyle.FixedSingle;}
    Button AddButton(string text,int x,int y,int w,Action action){var b=new PremiumButton{Text=text,BackColor=y>=140&&y<492?Theme.Surface:Theme.Background};b.SetBounds(x,y,w,44);b.Click+=delegate{try{action();}catch(Exception e){Error(e.Message);}};AddToSurface(b);return b;}
    void ToggleDetails(){detailsOpen=!detailsOpen;float scale;using(var g=CreateGraphics())scale=g.DpiY/96f;int shift=(int)(164*scale);SuspendLayout();AutoScrollPosition=Point.Empty;version.Top+=detailsOpen?shift:-shift;check.Top+=detailsOpen?shift:-shift;install.Top+=detailsOpen?shift:-shift;diagnose.Top+=detailsOpen?shift:-shift;logBox.Visible=detailsOpen;AutoScrollMinSize=new Size(0,(int)((detailsOpen?886:722)*scale));ResumeLayout();details.Text=detailsOpen?"Kayıtları gizle  ↑":"Kayıtları göster  ↓";}
    void UpdateBadge(){bool warning=status.Text.StartsWith("UYARI")||status.Text.StartsWith("Koruma")||status.Text.Contains("Motor kapandi");badge.Text=warning?"●  Kontrol gerekli":busy?"●  Hazırlanıyor":tunnel.Running?"●  Motor çalışıyor":"●  Bağlı değil";badge.ForeColor=warning?Theme.Warning:tunnel.Running?Theme.Lilac:Theme.Muted;}
    void Error(string message){MessageBox.Show(this,message,"NiyaziSUGAR Proxy");}
    void Save(){if(loadingTab||settings==null)return;try{settings.appMode=appMode.Checked;settings.game=game.Text;settings.selected=combo.SelectedIndex;var tab=settings.clientTabs[settings.activeTab];tab.game=settings.game;tab.selected=settings.selected;Profiles.Save(settings,profileDirectory);RefreshHealth();}catch{logBox.Text="Proxy kaydi saklanamadi; mevcut bilgiler bu oturumda kullanilabilir.";}}
    void RefreshProfiles(){bool before=loadingTab;loadingTab=true;try{int selected=settings.selected;combo.Items.Clear();foreach(var p in settings.profiles)combo.Items.Add(p);if(combo.Items.Count>0)combo.SelectedIndex=Math.Max(0,Math.Min(selected,combo.Items.Count-1));}finally{loadingTab=before;}}
    void LoadClientTab(){loadingTab=true;try{var tab=settings.clientTabs[settings.activeTab];settings.selected=tab.selected;settings.game=tab.game??"";RefreshProfiles();game.Text=settings.game;}finally{loadingTab=false;}RenderTabs();RefreshHealth();}
    void RenderTabs(){tabs.SetTabs(settings.clientTabs.Select(t=>"Client "+t.id).ToArray(),settings.activeTab);}
    internal void SwitchClientTab(int index){if(busy||index<0||index>=settings.clientTabs.Count||index==settings.activeTab)return;Save();settings.activeTab=index;LoadClientTab();Save();}
    internal void AddClientTab(){if(busy)return;Save();ClientTabs.Add(settings);LoadClientTab();Save();}
    internal void CloseClientTab(int index){if(busy||settings.clientTabs.Count<=1||index<0||index>=settings.clientTabs.Count)return;Save();ClientTabs.Close(settings,index);LoadClientTab();Save();status.Text="Durum: Sekme kapatıldı; açık oyun clientleri çalışmaya devam eder.";}
    void SetControls(){bool running=tunnel.Running;connect.Enabled=!busy&&!running;stop.Enabled=!busy&&running;launch.Enabled=!busy&&running;import.Enabled=manual.Enabled=choose.Enabled=combo.Enabled=game.Enabled=!busy&&(!running||tunnel.SessionMode);appMode.Enabled=!busy&&!running;tabs.Enabled=!busy&&(!running||tunnel.SessionMode);check.Enabled=!busy;install.Enabled=!busy&&update!=null&&new Version(update.version)>new Version(Program.AppVersion);diagnose.Enabled=!busy&&!running;UseWaitCursor=busy;UpdateBadge();}
    async Task DiagnoseAlpar(){
        if(busy)return;if(tunnel.Running){Error("Önce Durdur'a bas.");return;}
        if(combo.SelectedIndex<0||combo.SelectedIndex>=settings.profiles.Count){Error("Önce bir proxy profili seç.");return;}
        var selected=settings.profiles[combo.SelectedIndex];var profile=new Profile{server=selected.server,port=selected.port,username=selected.username,password=selected.password};
        busy=true;SetControls();status.Text="ALPAR2 TCP bağlantıları karşılaştırılıyor…";
        try{
            var report=await TcpComparison.RunAlpar(profile);
            string runtime=Path.Combine(Data.Home,"runtime");Data.PrivateDirectory(runtime);string file=Path.Combine(runtime,"alpar2-connection-test.log");
            File.WriteAllText(file,report,new System.Text.UTF8Encoding(false));
            if(!detailsOpen)ToggleDetails();logBox.Text=report;status.Text="Test tamamlandı. Bu sonuç oyun girişi değildir.";
            MessageBox.Show(this,"Karşılaştırma tamamlandı. Sonuç dosyası:"+Environment.NewLine+file+Environment.NewLine+Environment.NewLine+"Bu test oyun hesabına giriş yapmaz. Sessiz kalan sunucu tek başına arıza anlamına gelmez.","ALPAR2 TCP testi");
        }catch(Exception ex){Error(Data.Redact(ex.Message,profile));}
        finally{busy=false;SetControls();}
    }
    void Import(){using(var dialog=new OpenFileDialog{Filter="Proxy listesi (*.txt)|*.txt|Tum dosyalar|*.*"})if(dialog.ShowDialog(this)==DialogResult.OK){settings.profiles=Profiles.Import(dialog.FileName);foreach(var tab in settings.clientTabs)tab.selected=0;settings.selected=0;RefreshProfiles();Save();logBox.Text=settings.profiles.Count+" proxy yuklendi. Sifreler gosterilmez.";}}
    void Manual(){using(var dialog=new Form{Text="Proxy ekle",ClientSize=new Size(430,285),StartPosition=FormStartPosition.CenterParent,BackColor=BackColor,ForeColor=ForeColor,Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
        string[] labels={"Sunucu (IPv4 veya alan adi)","Port","Kullanici adi","Sifre"};var boxes=new TextBox[4];for(int i=0;i<4;i++){var l=new Label{Text=labels[i]};l.SetBounds(16,16+i*50,190,24);dialog.Controls.Add(l);boxes[i]=new TextBox();StyleInput(boxes[i]);boxes[i].SetBounds(210,16+i*50,200,25);dialog.Controls.Add(boxes[i]);}boxes[1].Text="1080";boxes[3].UseSystemPasswordChar=true;
        var hint=new Label{Text="Sifresiz proxy icin son iki alani bos birak."};hint.SetBounds(16,213,395,24);dialog.Controls.Add(hint);var ok=new PremiumButton{Text="Ekle",Primary=true};ok.SetBounds(300,245,100,30);dialog.Controls.Add(ok);
        ok.Click+=delegate{try{var p=new Profile{server=boxes[0].Text.Trim(),port=Int32.Parse(boxes[1].Text),username=boxes[2].Text,password=boxes[3].Text};p.Validate();settings.profiles.Add(p);settings.selected=settings.profiles.Count-1;RefreshProfiles();Save();dialog.Close();}catch(Exception e){MessageBox.Show(dialog,e.Message,"Proxy ekle");}};dialog.ShowDialog(this);
    }}
    void Choose(){using(var dialog=new OpenFileDialog{Filter="Oyun launcher (*.exe)|*.exe|Oyun istemcisi (*.bin)|*.bin"})if(dialog.ShowDialog(this)==DialogResult.OK){game.Text=dialog.FileName;Save();}}
    async Task Connect(){busy=true;SetControls();try{if(combo.SelectedIndex<0)throw new Exception("Once proxy ekle veya listeyi yukle.");Save();observed=warned=false;readLines=0;status.Text=appMode.Checked?"Durum: Uygulama modu hazirlaniyor...":"Durum: Tunel baslatiliyor...";await tunnel.Start(settings.profiles[combo.SelectedIndex],game.Text.Trim(),appMode.Checked);status.Text=appMode.Checked?"Durum: Hazır. Proxy seçip Client aç düğmesine bas.":"Durum: Motor baslatildi; oyunu yeniden ac.";}catch(Exception e){tunnel.Stop();status.Text="Durum: Bagli degil";Error(e.Message);}finally{busy=false;SetControls();}}
    void Stop(){tunnel.Stop();status.Text="Durum: Bagli degil";logBox.Text="Tunel durduruldu. Oyun baglantisini yenile.";SetControls();}
    async Task Launch(){busy=true;SetControls();try{
        if(combo.SelectedIndex<0)throw new Exception("Önce proxy seç.");Save();
        int pid=await tunnel.Launch(settings.profiles[combo.SelectedIndex],game.Text.Trim());
        status.Text="Durum: Client açıldı (PID "+pid+"). Diğer sekmeden yeni client açabilirsin.";
    }catch(Exception e){Error(e.Message);}finally{busy=false;SetControls();}}
    void RefreshHealth(){
        if(IsDisposed||settings==null||loadingTab||combo.SelectedIndex<0||!tunnel.Running){health.ShowValues("—","↓ —  ↑ —","Bekliyor",0);return;}
        var profile=settings.profiles[combo.SelectedIndex];string key=ProxyTelemetry.Key(profile);
        ProbeReading reading;latencyCache.TryGetValue(key,out reading);
        if(!probing&&(reading==null||DateTime.UtcNow-reading.At>TimeSpan.FromSeconds(10))&&WindowState!=FormWindowState.Minimized)MeasureLatency(profile,key);
        string latency=reading==null?"Ölçülüyor":reading.Ms.HasValue?reading.Ms.Value+" ms":"Yanıt yok";
        var document=ProxyTelemetry.Read(tunnel.MetricsPath);bool fresh=ProxyTelemetry.Fresh(document);
        var record=fresh&&document.items!=null?document.items.FirstOrDefault(item=>item.key==key):null;
        string traffic="↓ —  ↑ —";
        if(record!=null){ProxyTrafficRates rates;if(!trafficRates.TryGetValue(key,out rates)){rates=new ProxyTrafficRates();trafficRates[key]=rates;}rates.Update(document.sampleTicks,record.sent,record.received);traffic="↓ "+ProxyTelemetry.Rate(rates.Download)+"  ↑ "+ProxyTelemetry.Rate(rates.Upload);}
        int level=reading==null?0:ProxyTelemetry.Quality(reading.Ms,record);
        bool failure=record!=null&&record.lastFailure>record.lastSuccess&&DateTime.UtcNow.Ticks-record.lastFailure<TimeSpan.FromSeconds(30).Ticks;
        string quality=reading==null?"Ölçülüyor":failure?"Sorunlu":level==4?"Çok iyi":level==3?"İyi":level==2?"Orta":level==1?"Zayıf":"Yanıt yok";
        health.ShowValues(latency,traffic,quality,level);
    }
    async void MeasureLatency(Profile profile,string key){probing=true;try{
        int? ms=await ProxyTelemetry.Probe(profile);if(IsDisposed)return;latencyCache[key]=new ProbeReading{Ms=ms,At=DateTime.UtcNow};
    }catch{if(!IsDisposed)latencyCache[key]=new ProbeReading{Ms=null,At=DateTime.UtcNow};}finally{probing=false;if(!IsDisposed)RefreshHealth();}}
    internal static string[] ReadLog(string path) {
        using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using(var reader=new StreamReader(stream))return reader.ReadToEnd().Split(new[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries);
    }
    internal static bool EngineLoop(IEnumerable<string> lines,string motor) {return lines.Count(l=>l.IndexOf("router: found process path: "+motor,StringComparison.OrdinalIgnoreCase)>=0)>=100;}
    void TickLog(){if(busy)return;if(!tunnel.Running){if(tunnel.HasEngine){tunnel.Stop();status.Text="Durum: Motor kapandi; engine.log dosyasini kontrol et.";}SetControls();return;}if(!File.Exists(tunnel.LogPath))return;try{var lines=ReadLog(tunnel.LogPath);var fresh=lines.Skip(readLines).ToArray();
        string motor=tunnel.Motor;
        if(EngineLoop(fresh,motor)) {
            Stop();status.Text="Koruma: motor trafigi tunelde tekrarlandigi icin durduruldu.";
            logBox.Text="Ag dongusu algilandi. Interneti korumak icin tunel durduruldu; engine.log ve network-native.json dosyalarini kontrol et.";return;
        }
        foreach(string line in fresh){if(line.Contains("PROXY_CONNECT")||line.Contains("outbound/socks[sezar-proxy]"))observed=true;if(line.Contains("RELAY_ERROR")||line.Contains("HOST_ERROR")||line.Contains("IDENTITY_ERROR")||line.Contains("INJECT_ERROR")||line.Contains("failed to search process")||line.Contains("Access is denied")||(line.Contains("ERROR")&&line.Contains("outbound/socks[sezar-proxy]")))warned=true;}
        readLines=lines.Length;logBox.Text=String.Join(Environment.NewLine,lines.Skip(Math.Max(0,lines.Length-10)));status.Text=warned?"UYARI: Surec/proxy hatasi; engine.log dosyasini kontrol et.":observed?"Durum: Proxy kurali eslesti; sunucu baglantisini oyunda kontrol et.":"Durum: Motor hazir; oyun baglantisi bekleniyor.";
    }catch{}SetControls();}
    internal async void CheckUpdateQuietly(){try{var found=await Updates.Check();if(IsDisposed||busy||new Version(found.version)<=new Version(Program.AppVersion))return;update=found;version.Text="Yeni: "+found.version;SetControls();}catch{}}
    async Task CheckUpdate(){busy=true;SetControls();try{update=await Updates.Check();version.Text="Surum: "+Program.AppVersion;if(new Version(update.version)>new Version(Program.AppVersion))version.Text="Yeni: "+update.version;else Error("Guncelsin. Surum: "+Program.AppVersion);}catch(Exception e){update=null;Error("Guncelleme kontrol edilemedi: "+e.Message);}finally{busy=false;SetControls();}}
    async Task InstallUpdate(){if(update==null)return;if(MessageBox.Show(this,"Guncelleme tuneli durdurup uygulamayi yeniden acacak. Devam edilsin mi?","NiyaziSUGAR Proxy",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        busy=true;SetControls();try{string stage=await Updates.Stage(update);tunnel.Stop();Updates.StartWorker(stage);installClosing=true;Close();}catch(Exception e){Error("Guncelleme uygulanamadi: "+e.Message);}finally{busy=false;if(!IsDisposed)SetControls();}}
    protected override void Dispose(bool disposing){if(disposing){timer.Dispose();tunnel.Dispose();healthTip.Dispose();if(brandMark.Image!=null)brandMark.Image.Dispose();}base.Dispose(disposing);}
}
}


