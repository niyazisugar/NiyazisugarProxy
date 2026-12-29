using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
partial class MainForm {
    Panel header=new Panel(),tabs=new Panel();Panel[] pages;PremiumButton[] nav=new PremiumButton[4];
    PremiumCard connectionCard=new PremiumCard(),stateCard=new PremiumCard(),managementCard=new PremiumCard(),noticeCard=new PremiumCard();
    PremiumCard gameField=new PremiumCard(),ipField=new PremiumCard();
    PremiumIcon brandMark=new PremiumIcon{Symbol="logo"},stateIcon=new PremiumIcon{Symbol="shield"};
    PremiumBrand brand=new PremiumBrand();Label brandSub=new Label(),versionBadge=new PremiumVersionBadge(),clientBadge=new PremiumBadge();
    Label proxyLabel=new PremiumHelpLabel(),serverLabel=new PremiumHelpLabel(),gameLabel=new PremiumHelpLabel(),ipLabel=new PremiumHelpLabel(),fileName=new Label(),filePath=new Label(),fileHint=new Label();
    Label stateHeading=new Label(),stateTitle=new Label(),stateDescription=new Label(),selectedProxyCaption=new Label(),selectedProxyValue=new Label(),selectedServerCaption=new Label(),selectedServerValue=new Label(),managementHeading=new Label(),footer=new Label(),footerRight=new Label();
    PremiumButton changeProxy,listLink,tcpTest,addClient,closeClient;PremiumButton[] clientTabs=new PremiumButton[ClientTabs.Limit];PremiumToggle perClient=new PremiumToggle();PremiumIcon fileIcon=new PremiumIcon{Symbol="file"},noticeIcon=new PremiumIcon{Symbol="info"};
    PremiumCard appearanceCard=new PremiumCard(),applicationCard=new PremiumCard(),appearancePreview=new PremiumCard(),settingsNotice=new PremiumCard(),previewInput=new PremiumCard();
    Label settingsTitle=new Label(),settingsSub=new Label(),appearanceTitle=new Label(),themeCaption=new Label(),accentCaption=new Label(),previewCaption=new Label(),applicationTitle=new Label(),versionCaption=new Label(),installedVersion=new Label(),updateHint=new Label(),logFolderTitle=new Label(),logFolderSub=new Label(),logFolderPath=new Label(),settingsSaved=new Label();
    PremiumButton openSettingsLogs,previewButton;Swatch[] swatches=new Swatch[4];Label previewPlaceholder=new Label();PremiumButton[] previewNav=new PremiumButton[4];
    PremiumIcon settingsIcon=new PremiumIcon{Symbol="gear"},appearanceIcon=new PremiumIcon{Symbol="palette"},applicationIcon=new PremiumIcon{Symbol="cube"},folderIcon=new PremiumIcon{Symbol="folder"},privacyIcon=new PremiumIcon{Symbol="shield-check"};
    PremiumCard logCard=new PremiumCard(),searchField=new PremiumCard();Label logsTitle=new Label(),logsSub=new Label(),logCount=new Label(),privacy=new Label();TextBox search=new PremiumSearchBox();PremiumIcon searchIcon=new PremiumIcon{Symbol="search"};
    ComboBox levelFilter=new PremiumComboBox();PremiumToggle autoScroll=new PremiumToggle();PremiumButton pauseLogs,copyLogs;DataGridView logGrid=new DataGridView();
    readonly LogBook logBook=new LogBook();List<LogEntry> visibleLogs=new List<LogEntry>(),frozenLogs;bool logDirty=true,viewPaused;int renderedRevision=-1,selectedPage;long expandedLog=-1;string designAccent="Gold";
    float uiDpi=1,layoutScale=1;readonly ToolTip fieldTips=new ToolTip();readonly Dictionary<string,Font> designFonts=new Dictionary<string,Font>();
    Panel[] rules=new Panel[8];PremiumIcon[] detailsIcons=new PremiumIcon[2];
    void InitializeDesign(){
        AutoScaleMode=AutoScaleMode.None;Text="NiyaziSUGAR Proxy";FormBorderStyle=FormBorderStyle.None;DoubleBuffered=true;StartPosition=FormStartPosition.CenterScreen;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))uiDpi=g.DpiX/96f;UpdateMinimumSize(Screen.FromPoint(Cursor.Position).WorkingArea.Size);ClientSize=WindowGeometry.Restore(preferences.LayoutRevision<1?0:preferences.WindowWidth,preferences.LayoutRevision<1?0:preferences.WindowHeight,Screen.FromPoint(Cursor.Position).WorkingArea.Size);
        BackColor=Palette.Background;Font=new Font("Segoe UI",12);header.BackColor=BackColor;Controls.Add(header);Controls.Add(tabs);
        pages=new Panel[]{new Panel{AutoScroll=true},new Panel{AutoScroll=true},new Panel{AutoScroll=true}};foreach(var page in pages){page.Dock=DockStyle.Fill;page.BackColor=BackColor;tabs.Controls.Add(page);}
        header.Controls.AddRange(new Control[]{brandMark,brand,brandSub,versionBadge});brand.Text="NiyaziSUGAR";brandSub.Text="P R O X Y";versionBadge.Text="v"+Updates.Current.ToString(3);header.MouseDown+=DragWindow;brand.MouseDown+=DragWindow;brandMark.MouseDown+=DragWindow;
        string[] labels={"Bağlantı","Proxy Listesi","Ayarlar","Loglar"},icons={"link","list","gear","file"};for(int i=0;i<4;i++){int page=i;nav[i]=Button(header,labels[i],icons[i],"nav",delegate{if(page==1)ShowProxyList();else ShowPage(page==0?0:page-1);});}
        minimize=Button(header,"—","","bare",delegate{WindowState=FormWindowState.Minimized;});close=Button(header,"×","","bare",delegate{Close();});minimize.TabStop=close.TabStop=false;
        for(int i=0;i<rules.Length;i++)rules[i]=new Panel{BackColor=Palette.Border};header.Controls.Add(rules[0]);
        BuildConnection();BuildSettings();BuildLogPage();fieldTips.SetToolTip(proxyLabel,"Bu client için kullanılacak SOCKS5 proxy.");fieldTips.SetToolTip(serverLabel,"Kayıtlı sunuculardan seçim yapın.");fieldTips.SetToolTip(gameLabel,"Launcher EXE ve aynı klasördeki BIN dosyaları desteklenir.");fieldTips.SetToolTip(ipLabel,"İsteğe bağlı. Oyun zaten tanınır; bu adrese giden bağlantılar ayrıca proxy'ye yönlendirilir.");status.TextChanged+=delegate{RefreshConnectionStatus();};theme.SelectedIndex=preferences.Light?1:0;
        designAccent=String.IsNullOrEmpty(preferences.PremiumAccent)?"Gold":preferences.PremiumAccent;
        theme.SelectedIndexChanged+=delegate{ApplyTheme();Persist();};
        ResizeRedraw=true;
    }
    PremiumButton Button(Control parent,string text,string icon,string kind,EventHandler action){var button=new PremiumButton{Text=text,Symbol=icon,Kind=kind};button.Click+=action;parent.Controls.Add(button);return button;}
    void Add(Control parent,params Control[] items){parent.Controls.AddRange(items);foreach(var item in items){if(item is Label){item.BackColor=Color.Transparent;item.ForeColor=Palette.Text;((Label)item).AutoEllipsis=true;}if(item is TextBox){((TextBox)item).BorderStyle=BorderStyle.None;item.BackColor=Palette.Field;item.ForeColor=Palette.Text;}}}
    void BuildConnection(){
        var page=pages[0];Add(page,connectionCard,stateCard,managementCard,noticeCard,footer,footerRight);slots[0].Card=connectionCard;
        for(int i=0;i<clientTabs.Length;i++){int index=i;clientTabs[i]=Button(connectionCard,"","","nav",delegate{SwitchClient(index);});}
        addClient=Button(connectionCard,"","plus","bare",delegate{AddClient();});closeClient=Button(connectionCard,"×","","bare",delegate{CloseClient();});addClient.AccessibleName="Yeni client sekmesi";closeClient.AccessibleName="Client sekmesini kapat";fieldTips.SetToolTip(addClient,"Yeni client sekmesi ekle");fieldTips.SetToolTip(closeClient,"Seçili client sekmesini kapat");
        perClient.Text="Client başına ayrı proxy";perClient.CheckedChanged+=delegate{Persist();RefreshConnectionStatus();};fieldTips.SetToolTip(perClient,"Aynı oyunu her sekmede farklı proxy ile açar. Yalnızca bu uygulamadaki Oyunu Aç ile açılan clientler proxy kullanır.\nIPv4 TCP; web (80/443) normal internetten çıkar. İlk kullanımda ek motor indirilir (WinDivert sürücüsü);\nantivirüs veya oyun koruması buna itiraz ederse kapatıp normal modu kullanın.");
        clientBadge.Text="Doğrulanmadı";proxyLabel.Text="Proxy";serverLabel.Text="Sunucu";gameLabel.Text="Oyun Dosyası";ipLabel.Text="Sunucu IP Adresi";fileHint.Text="EXE ve BIN dosyaları desteklenir.";
        Add(connectionCard,perClient,clientBadge,proxyLabel,serverLabel,gameLabel,ipLabel,slots[0].Proxy,slots[0].Server,gameField,ipField,fileHint);
        Add(gameField,fileIcon,fileName,filePath);slots[0].Select=Button(gameField,"Dosya Seç","folder","gold",delegate{SelectSlot(0);});
        Add(ipField,serverIP);changeProxy=Button(connectionCard,"Değiştir","swap","outline",delegate{proxies.Focus();proxies.DroppedDown=true;});
        slots[0].Save=Button(connectionCard,"Kaydet","save","outline",delegate{SaveServer(0);UpdateConnectionDetails();});
        connect=slots[0].Connect=Button(connectionCard,"Bağlan","link","primary",Connect);stop=slots[0].Stop=Button(connectionCard,"Durdur","stop","danger",Stop);slots[0].Launch=Button(connectionCard,"Oyunu Aç","play","outline",delegate{LaunchSlot(0);});
        slots[0].Server.SelectedIndexChanged+=delegate{var selected=slots[0].Server.SelectedItem as ServerProfile;if(selected!=null){serverIP.Text=selected.IP;Persist();}UpdateConnectionDetails();};serverIP.TextChanged+=delegate{Persist();UpdateConnectionDetails();};
        BuildProxyProbe();stateHeading.Text="Bağlantı Durumu";selectedProxyCaption.Text="Seçili Proxy";selectedServerCaption.Text="Sunucu";detailsIcons[0]=new PremiumIcon{Symbol="link"};detailsIcons[1]=new PremiumIcon{Symbol="database"};
        Add(stateCard,stateHeading,stateIcon,stateTitle,stateDescription,selectedProxyCaption,selectedProxyValue,selectedServerCaption,selectedServerValue,detailsIcons[0],detailsIcons[1],rules[1]);
        managementHeading.Text="Proxy Yönetimi";Add(managementCard,managementHeading);add=slots[0].Add=Button(managementCard,"Proxy Ekle","plus","teal",AddProxy);load=Button(managementCard,"Liste İçe Aktar","upload","outline",LoadList);listLink=Button(managementCard,"Kayıtlı Proxyler  →","","link",delegate{ShowProxyList();});tcpTest=Button(managementCard,"TCP Testi  →","","link",delegate{ShowTcpTest();});fieldTips.SetToolTip(tcpTest,"Bir sunucuya doğrudan ve seçili proxy üzerinden bağlanmayı karşılaştırır.");
        Add(noticeCard,noticeIcon,status);footer.Text="●   Hazır";footerRight.Text="Bağlantı bilgileri bu bilgisayarda saklanır.";footerRight.TextAlign=ContentAlignment.MiddleRight;noticeCard.BorderColor=Palette.Gold;noticeCard.FillColor=Color.FromArgb(43,34,18);status.Text="Hazır. Client ve proxy seçerek başlayın.";
    }
    void BuildSettings(){
        var page=pages[1];settingsTitle.Text="Ayarlar";settingsSub.Text="Görünümü ve uygulama tercihlerini düzenle.";appearanceTitle.Text="Görünüm";applicationTitle.Text="Uygulama";themeCaption.Text="Tema";accentCaption.Text="Vurgu Rengi";previewCaption.Text="Önizleme";
        Add(page,settingsIcon,settingsTitle,settingsSub,appearanceCard,applicationCard,settingsNotice);Add(appearanceCard,appearanceIcon,appearanceTitle,rules[2],themeCaption,theme,accentCaption,rules[3],previewCaption,appearancePreview);
        theme.Items.AddRange(new object[]{"Karanlık","Açık"});Color[] colors={Color.FromArgb(232,190,104),Color.FromArgb(20,211,204),Color.FromArgb(129,91,229),Color.FromArgb(49,146,245)};string[] names={"Gold","Turquoise","Purple","Blue"};for(int i=0;i<4;i++){int index=i;swatches[i]=new Swatch{ColorValue=colors[i],AccessibleName=names[i]};swatches[i].Click+=delegate{designAccent=names[index];ApplyTheme();Persist();};appearanceCard.Controls.Add(swatches[i]);}
        previewPlaceholder.Text="Örnek bir giriş alanı...";Add(appearancePreview,previewInput);Add(previewInput,previewPlaceholder);previewButton=Button(appearancePreview,"Örnek Buton","","primary",delegate{});
        string[] labels={"Bağlantı","Proxy Listesi","Ayarlar","Loglar"},icons={"link","list","gear","file"};for(int i=0;i<4;i++)previewNav[i]=Button(appearancePreview,labels[i],icons[i],"nav",delegate{});previewNav[2].Selected=true;
        versionCaption.Text="Yüklü Sürüm";installedVersion.Text="v"+Updates.Current.ToString(3);updateHint.Text="Güncelleme durumu henüz kontrol edilmedi.";logFolderTitle.Text="Log Dosyaları";logFolderSub.Text="Uygulamaya ait log dosyalarını görüntüleyebilirsiniz.";logFolderPath.Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"NiyazisugarProxy-Loglar");
        Add(applicationCard,applicationIcon,applicationTitle,rules[4],versionCaption,installedVersion,rules[5],updateHint,rules[6],folderIcon,logFolderTitle,logFolderSub,logFolderPath);
        update=Button(applicationCard,"Güncellemeleri Kontrol Et","refresh","outline",CheckUpdates);openSettingsLogs=Button(applicationCard,"Log Klasörünü Aç","folder","gold",OpenLogs);
        settingsSaved.Text="Görünüm ve sunucu kayıtları bu bilgisayarda otomatik saklanır.";settingsNotice.FillColor=Color.FromArgb(14,39,36);settingsNotice.BorderColor=Color.FromArgb(37,83,75);Add(settingsNotice,new PremiumIcon{Symbol="check-circle",Ink=Palette.Turquoise},settingsSaved);
    }
    void BuildLogPage(){
        var page=pages[2];logsTitle.Text="Loglar";logsSub.Text="Bağlantı olaylarını ve uygulama kayıtlarını incele.";Add(page,logsTitle,logsSub,logCard,privacy,privacyIcon,rules[7]);
        Add(logCard,searchField,levelFilter,autoScroll,logGrid,logCount);Add(searchField,searchIcon,search);search.AccessibleName="Loglarda ara";search.TextChanged+=delegate{logDirty=true;RefreshLogView(true);};
        levelFilter.Items.AddRange(new object[]{"Tüm Seviyeler","INFO","UYARI","HATA","DEBUG"});levelFilter.SelectedIndex=Math.Max(0,Math.Min(4,preferences.LogLevel));levelFilter.SelectedIndexChanged+=delegate{logDirty=true;RefreshLogView(true);Persist();};
        autoScroll.Text="Otomatik Kaydır";autoScroll.Checked=preferences.LogAutoScroll;autoScroll.CheckedChanged+=delegate{Persist();};pauseLogs=Button(logCard,"Görünümü Duraklat","pause","gold",delegate{SetLogPaused(!viewPaused);});
        sendReport=Button(logCard,"Log Klasörünü Aç","folder","teal",OpenLogs);copyLogs=Button(logCard,"Görünen Logları Kopyala","copy","teal",delegate{try{Clipboard.SetText(LogBook.Text(visibleLogs).Length==0?" ":LogBook.Text(visibleLogs));}catch(Exception ex){Error(ex);}});
        privacy.Text="Proxy kullanıcı adları ve şifreleri kayıtlarda gizlenir.";
        logGrid.VirtualMode=true;logGrid.ReadOnly=true;logGrid.AllowUserToAddRows=logGrid.AllowUserToDeleteRows=logGrid.AllowUserToResizeRows=false;logGrid.RowHeadersVisible=false;logGrid.MultiSelect=false;logGrid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;logGrid.BorderStyle=BorderStyle.None;logGrid.EnableHeadersVisualStyles=false;logGrid.AutoGenerateColumns=false;logGrid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;logGrid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        logGrid.Columns.Add(new DataGridViewTextBoxColumn{Name="Saat",HeaderText="Saat"});logGrid.Columns.Add(new DataGridViewTextBoxColumn{Name="Seviye",HeaderText="Seviye"});logGrid.Columns.Add(new DataGridViewTextBoxColumn{Name="Olay",HeaderText="Olay",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill});
        logGrid.CellValueNeeded+=delegate(object sender,DataGridViewCellValueEventArgs e){if(e.RowIndex>=visibleLogs.Count)return;var row=visibleLogs[e.RowIndex];e.Value=e.ColumnIndex==0?row.Time:e.ColumnIndex==1?row.Level:row.Message;};
        logGrid.CellPainting+=PaintLogCell;logGrid.RowPostPaint+=PaintLogDetails;logGrid.CellClick+=delegate(object sender,DataGridViewCellEventArgs e){if(e.RowIndex<0||e.RowIndex>=visibleLogs.Count)return;long previous=expandedLog;expandedLog=expandedLog==visibleLogs[e.RowIndex].Id?-1:visibleLogs[e.RowIndex].Id;for(int i=0;i<visibleLogs.Count;i++)if(visibleLogs[i].Id==previous||visibleLogs[i].Id==expandedLog)logGrid.Rows[i].Height=(int)((visibleLogs[i].Id==expandedLog?150:52)*layoutScale);logGrid.Invalidate();};
    }
    Font DFont(float pixels,bool bold){float size=(float)(Math.Round(Math.Max(8,pixels*layoutScale)*2)/2);string key=size.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+(bold?"b":"r");Font font;if(!designFonts.TryGetValue(key,out font)){font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);designFonts[key]=font;}return font;}
    Font MonoFont(){float size=(float)(Math.Round(Math.Max(8.5,18*layoutScale)*2)/2);string key="mono"+size.ToString("F1");Font font;if(!designFonts.TryGetValue(key,out font)){font=new Font("Consolas",size,FontStyle.Regular,GraphicsUnit.Pixel);designFonts[key]=font;}return font;}
    void Place(Control control,float x,float y,float w,float h,float font=22,bool bold=false){control.SetBounds((int)Math.Round(x*layoutScale),(int)Math.Round(y*layoutScale),Math.Max(1,(int)Math.Round(w*layoutScale)),Math.Max(1,(int)Math.Round(h*layoutScale)));if(!(control is PremiumIcon)&&!(control is Panel))control.Font=DFont(font,bold);var card=control as PremiumCard;if(card!=null)card.Radius=Math.Max(4,(int)(12*layoutScale));var combo=control as ComboBox;if(combo!=null){combo.ItemHeight=Math.Max(14,(int)Math.Round((h-8)*layoutScale));combo.Height=(int)Math.Round(h*layoutScale);}}
    void UpdateMinimumSize(Size work){MinimumSize=new Size(Math.Min(640,Math.Max(480,work.Width-40)),Math.Min(460,Math.Max(360,work.Height-40)));}
    void LayoutWindow(){
        if(pages==null||initializing||closing||Disposing||IsDisposed)return;SuspendLayout();foreach(var page in pages)page.SuspendLayout();try{
            // Scale the approved desktop composition as a whole, including on 800px displays.
            bool compact=false;layoutScale=Math.Min(ClientSize.Width/1484f,ClientSize.Height/1060f);float width=ClientSize.Width/layoutScale,headerHeight=compact?180:118;header.SetBounds(0,0,ClientSize.Width,(int)(headerHeight*layoutScale));tabs.SetBounds(0,header.Height,ClientSize.Width,Math.Max(1,ClientSize.Height-header.Height));
            Place(brandMark,22,37,60,65);Place(brand,100,35,232,43,34,true);Place(brandSub,103,80,220,24,16);Place(versionBadge,336,48,80,36,19);
            float navX=compact?25:498,navY=compact?115:30;for(int i=0;i<4;i++)Place(nav[i],navX+i*184,navY,172,compact?56:82,22);
            Place(minimize,width-144,21,50,40,27);Place(close,width-74,21,50,40,31);Place(rules[0],0,headerHeight-1,width,1);
            foreach(var page in pages)page.AutoScrollPosition=Point.Empty;float contentWidth=width-68;
            LayoutConnection(width-44,compact);LayoutSettings(contentWidth+16,compact);LayoutLogs(width,compact);
        }finally{foreach(var page in pages)page.ResumeLayout(true);ResumeLayout(true);}}
    void ConnectionPlace(Control control,float x,float y,float w,float h,float font=22,bool bold=false){Place(control,x,y*1.02f,w,h*1.02f,font,bold);}
    void LayoutTabs(float left){
        int count=preferences.Clients.Count;float room=left-28-222-16-96,each=Math.Min(142,room/count);
        for(int i=0;i<clientTabs.Length;i++){
            var tab=clientTabs[i];tab.Visible=i<count;tab.Selected=i==preferences.ActiveClient;
            if(i<count){tab.Text=(each<112?"":"Client ")+preferences.Clients[i].Id;tab.AccessibleName="Client "+preferences.Clients[i].Id;}
            ConnectionPlace(tab,28+(i<count?i:0)*each,18,each,56,each<112?22:24,true);tab.Invalidate();
        }
        ConnectionPlace(addClient,32+count*each,24,44,44,22);ConnectionPlace(closeClient,78+count*each,24,44,44,28);
    }
    void RenderTabs(){if(!initializing){LayoutTabs((ClientSize.Width/layoutScale-44)*.645f);SetBusy(engine!=null||starting);}}
    void LayoutConnection(float width,bool compact){
        float left=compact?width:width*.645f,right=width-left-18;ConnectionPlace(connectionCard,12,20,left,764);LayoutTabs(left);ConnectionPlace(clientBadge,left-222,27,194,45,20,true);
        ConnectionPlace(proxyLabel,28,90,left-56,35,24,true);ConnectionPlace(proxies,28,132,left-250,60,24);ConnectionPlace(changeProxy,left-204,132,176,60,21);
        ConnectionPlace(serverLabel,28,216,left-56,35,24,true);ConnectionPlace(slots[0].Server,28,259,left-56,60,24);ConnectionPlace(gameLabel,28,343,left-56,35,24,true);
        ConnectionPlace(gameField,28,385,left-56,90);ConnectionPlace(fileIcon,26,20,43,48);ConnectionPlace(fileName,104,18,left-368,30,24,true);ConnectionPlace(filePath,104,50,left-368,28,19);ConnectionPlace(slots[0].Select,left-250,14,180,62,21);ConnectionPlace(fileHint,28,489,left-426,30,19);ConnectionPlace(perClient,left-378,484,350,40,20);
        ConnectionPlace(ipLabel,28,540,left-56,35,24,true);ConnectionPlace(ipField,28,575,left-250,60);ConnectionPlace(serverIP,20,18,left-290,30,23);ConnectionPlace(slots[0].Save,left-204,575,176,60,21);
        float actionWidth=left-56,primaryWidth=actionWidth*.375f,stopWidth=actionWidth*.292f;ConnectionPlace(connect,28,666,primaryWidth,72,24,true);ConnectionPlace(stop,44+primaryWidth,666,stopWidth,72,23,true);ConnectionPlace(slots[0].Launch,64+primaryWidth+stopWidth,666,actionWidth-primaryWidth-stopWidth-36,72,23,true);
        float rightX=compact?12:30+left,rightY=compact?804:20;if(compact)right=left;
        ConnectionPlace(stateCard,rightX,rightY,right,494);ConnectionPlace(stateHeading,30,26,right-190,46,28,true);ConnectionPlace(measureProxy,right-130,28,100,42,20);
        ConnectionPlace(stateIcon,right/2-29,82,58,60);ConnectionPlace(stateTitle,20,154,right-40,40,27,true);stateTitle.TextAlign=ContentAlignment.MiddleCenter;ConnectionPlace(stateDescription,30,204,right-60,55,19);stateDescription.TextAlign=ContentAlignment.TopCenter;ConnectionPlace(rules[1],30,270,right-60,1);
        ConnectionPlace(detailsIcons[0],32,292,24,24);ConnectionPlace(detailsIcons[1],32,330,24,24);ConnectionPlace(selectedProxyCaption,84,285,145,33,20);ConnectionPlace(selectedProxyValue,215,285,right-245,33,20);selectedProxyValue.TextAlign=ContentAlignment.MiddleRight;ConnectionPlace(selectedServerCaption,84,323,130,33,20);ConnectionPlace(selectedServerValue,215,323,right-245,33,20);selectedServerValue.TextAlign=ContentAlignment.MiddleRight;
        ConnectionPlace(latencyCaption,32,361,190,33,20);ConnectionPlace(latencyValue,224,361,right-254,33,20);ConnectionPlace(exitCaption,32,399,140,33,20);ConnectionPlace(exitValue,180,399,right-210,33,20);ConnectionPlace(countryCaption,32,437,140,33,20);ConnectionPlace(countryValue,180,437,right-210,33,20);
        ConnectionPlace(managementCard,rightX,rightY+512,right,252);ConnectionPlace(managementHeading,30,25,right-60,42,29,true);ConnectionPlace(add,30,90,(right-80)/2,72,21,true);ConnectionPlace(load,50+(right-80)/2,90,(right-80)/2,72,20);ConnectionPlace(listLink,20,181,right-220,45,21,true);ConnectionPlace(tcpTest,right-190,181,170,45,21,true);
        float noticeY=compact?rightY+784:802;ConnectionPlace(noticeCard,12,noticeY,width,60);ConnectionPlace(noticeIcon,20,17,27,27);ConnectionPlace(status,72,13,width-96,40,18);ConnectionPlace(footer,16,noticeY+77,320,30,18);ConnectionPlace(footerRight,Math.Max(360,width-490),noticeY+77,Math.Min(490,width-350),30,18);pages[0].AutoScrollMinSize=new Size(0,(int)((noticeY+122)*1.02f*layoutScale));
    }
    void LayoutSettings(float width,bool compact){
        Place(settingsIcon,40,36,57,57);Place(settingsTitle,136,34,width-130,62,52,true);Place(settingsSub,136,100,width-130,38,24);
        float left=compact?width:width*.568f,right=width-left-20;Place(appearanceCard,26,146,left,667);Place(appearanceIcon,34,27,37,37);Place(appearanceTitle,92,27,left-124,46,29,true);Place(rules[2],32,84,left-64,1);Place(themeCaption,32,108,left-64,35,23,true);Place(theme,32,144,left-64,56,23);Place(accentCaption,32,235,left-64,35,23,true);
        for(int i=0;i<4;i++)Place(swatches[i],34+i*96,280,74,74);Place(rules[3],32,382,left-64,1);Place(previewCaption,32,402,left-64,35,23,true);Place(appearancePreview,32,446,left-64,191);
        float previewWidth=left-64;for(int i=0;i<4;i++)Place(previewNav[i],18+i*(previewWidth-36)/4,18,(previewWidth-36)/4,61,18);Place(previewInput,24,108,previewWidth-258,52);Place(previewPlaceholder,18,13,previewWidth-288,30,19);Place(previewButton,previewWidth-234,108,210,52,20);
        float appX=compact?26:46+left,appY=compact?835:146;if(compact)right=left;Place(applicationCard,appX,appY,right,667);Place(applicationIcon,34,27,36,38);Place(applicationTitle,92,27,right-124,46,29,true);Place(rules[4],32,84,right-64,1);Place(versionCaption,32,110,right-64,35,23,true);Place(installedVersion,32,148,right-64,43,33,true);Place(rules[5],32,205,right-64,1);
        Place(update,32,236,right-64,60,22);Place(updateHint,32,317,right-64,59,19);Place(rules[6],32,380,right-64,1);Place(folderIcon,34,414,36,36);Place(logFolderTitle,88,413,right-120,42,27,true);Place(logFolderSub,32,465,right-64,50,20);Place(openSettingsLogs,32,521,right-64,66,23);Place(logFolderPath,32,609,right-64,44,19);
        float bottom=compact?1524:837;Place(settingsNotice,26,bottom,width,76);Place(settingsNotice.Controls[0],30,20,35,35);Place(settingsSaved,126,20,width-160,48,20);pages[1].AutoScrollMinSize=new Size(0,(int)((bottom+100)*layoutScale));
    }
    void LayoutLogs(float width,bool compact){
        Place(logsTitle,38,0,width-76,66,46,true);Place(logsSub,38,65,width-76,40,22);float cardWidth=width-48,cardHeight=Math.Max(compact?620:690,tabs.ClientSize.Height/layoutScale-184);Place(logCard,24,104,cardWidth,cardHeight);
        if(compact){Place(searchField,18,20,cardWidth-36,56);Place(levelFilter,18,92,220,56,21);Place(autoScroll,254,92,Math.Max(180,cardWidth-272),56,20);Place(pauseLogs,18,166,cardWidth-36,56,21);}else{Place(searchField,18,20,cardWidth*.414f,56);Place(levelFilter,cardWidth*.43f,20,cardWidth*.17f,56,21);Place(autoScroll,cardWidth*.623f,20,cardWidth*.18f,56,20);Place(pauseLogs,cardWidth*.806f,20,cardWidth*.182f,56,20);}
        Place(searchIcon,20,16,27,27);Place(search,64,15,searchField.Width/layoutScale-80,32,21);Place(logGrid,10,compact?244:100,cardWidth-20,cardHeight-(compact?408:196));
        Place(sendReport,18,cardHeight-74,242,52,20);Place(copyLogs,compact?18:278,compact?cardHeight-136:cardHeight-74,compact?cardWidth-36:296,52,20);Place(logCount,compact?278:cardWidth-280,cardHeight-60,compact?cardWidth-296:260,34,19);logCount.TextAlign=ContentAlignment.MiddleRight;
        logGrid.ColumnHeadersHeight=(int)(48*layoutScale);logGrid.RowTemplate.Height=(int)(52*layoutScale);logGrid.Columns[0].Width=(int)(208*layoutScale);logGrid.Columns[1].Width=(int)(158*layoutScale);logGrid.DefaultCellStyle.Font=MonoFont();logGrid.ColumnHeadersDefaultCellStyle.Font=DFont(20,false);logGrid.ColumnHeadersDefaultCellStyle.Padding=new Padding((int)(28*layoutScale),0,0,0);logGrid.DefaultCellStyle.Padding=new Padding((int)(28*layoutScale),0,0,0);
        foreach(DataGridViewRow row in logGrid.Rows)row.Height=(int)((row.Index<visibleLogs.Count&&visibleLogs[row.Index].Id==expandedLog?150:52)*layoutScale);
        Place(rules[7],24,cardHeight+122,width-48,1);Place(privacyIcon,32,cardHeight+140,26,28);Place(privacy,74,cardHeight+140,width-108,44,18);pages[2].AutoScrollMinSize=new Size(0,(int)((cardHeight+184)*layoutScale));
    }
    void ShowPage(int page){selectedPage=page;for(int i=0;i<pages.Length;i++)pages[i].Visible=i==page;for(int i=0;i<nav.Length;i++){nav[i].Selected=i==(page==0?0:page+1);nav[i].Invalidate();}LayoutWindow();if(page==2)RefreshLogView(true);}
    void UpdateGameFile(){fileName.Text=String.IsNullOrEmpty(launcherPath)?"Oyun dosyası seçilmedi":Path.GetFileName(launcherPath);filePath.Text=String.IsNullOrEmpty(launcherPath)?"EXE veya BIN dosyanızı seçin.":Path.GetDirectoryName(launcherPath);}
    void UpdateConnectionDetails(){
        selectedProxyValue.Text=proxies.SelectedItem==null?"—":proxies.SelectedItem.ToString();
        // Show the saved name only while the IP field still holds that server's address.
        var server=slots[0].Server.SelectedItem as ServerProfile;string ip=serverIP.Text.Trim();
        selectedServerValue.Text=server!=null&&server.IP==ip?server.Name:ip.Length==0?"—":ip;
    }
    string connectionState="";RelayStats traffic;bool launchWarned;TrafficRates rates=new TrafficRates();long? latency;
    void ResetTraffic(){traffic=null;launchWarned=false;rates=new TrafficRates();RefreshConnectionStatus();}
    bool LaunchUnseen{get{return ready&&Tab.LaunchedAt<DateTime.UtcNow.AddSeconds(-60)&&(traffic==null||traffic.BytesUp+traffic.BytesDown==0);}}
    static string ByteText(long bytes){return bytes<1024?bytes+" B":bytes<1048576?(bytes/1024)+" KB":(bytes/1048576.0).ToString("F1")+" MB";}
    // Reports what the local bridge has actually carried; engine startup alone is never shown as success.
    internal static string TrafficState(bool starting,bool ready,RelayStats stats){
        if(starting)return "starting";if(!ready)return "off";if(stats==null)return "waiting";
        return stats.Verified>0?"verified":stats.LastError!=null?"error":"waiting";
    }
    void RefreshTraffic(){
        var proxy=proxies.SelectedItem as ProxyItem;if(!ready||(scope==null?relays==null:proxy==null))return;
        var previous=traffic;double download=rates.Download,upload=rates.Upload;traffic=scope!=null?scope.Stats(proxy):relays[0].Stats();rates.Update(traffic.SampledAt,traffic.BytesUp,traffic.BytesDown);
        if(LaunchUnseen!=launchWarned){launchWarned=LaunchUnseen;if(launchWarned)Log(LogBook.Line("WARN","Launcher açılalı 60 saniye oldu, proxy üzerinden oyun trafiği geçmedi. Oyuna girildiyse oyun proxy kullanmıyor."));RefreshConnectionStatus();return;}
        if(previous!=null&&previous.Verified==traffic.Verified&&previous.BytesUp==traffic.BytesUp&&previous.BytesDown==traffic.BytesDown&&previous.LastError==traffic.LastError&&download==rates.Download&&upload==rates.Upload)return;
        RefreshConnectionStatus();
    }
    void SetText(Control control,string text){if(control.Text!=text)control.Text=text;}
    void RefreshConnectionStatus(){
        if(stateTitle==null||stateTitle.IsDisposed)return;UpdateConnectionDetails();if(!ready){traffic=null;rates=new TrafficRates();}ShowLatency();
        string state=TrafficState(starting,ready,traffic),badge,title,description,foot;
        if(state=="starting"){badge="Başlatılıyor";title="Motor başlatılıyor";description="Proxy yapılandırması kontrol ediliyor.";foot="Başlatılıyor";}
        else if(state=="verified"){badge="Proxy aktif";title="Oyun proxy üzerinden bağlı";description=traffic.Verified+" bağlantı · ↓ "+ByteText(traffic.BytesDown)+" · ↑ "+ByteText(traffic.BytesUp)+"\nHız: ↓ "+TrafficRates.Text(rates.Download)+" · ↑ "+TrafficRates.Text(rates.Upload);foot="Proxy aktif";}
        else if(state=="error"){badge="Proxy hatası";title="Proxy bağlantısı kurulamadı";description=Char.ToUpper(traffic.LastError[0],System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))+traffic.LastError.Substring(1)+".";foot="Proxy hatası";}
        else if(state=="waiting"){badge="Doğrulanmadı";title="Oyun bağlantısı bekleniyor";description=LaunchUnseen?"Henüz oyun trafiği yok. Oyuna girdiyseniz oyun proxy kullanmıyor; logu inceleyin.":scope!=null?"Motor hazır. Bu sekmenin proxysini kullanan client bekleniyor.":"Motor hazır. Proxy üzerinden henüz oyun trafiği geçmedi.";foot="Motor hazır";}
        else{badge="Bağlı değil";title="Bağlantı bekleniyor";description="Proxy ve oyun dosyasını seçerek bağlantıyı başlatın.";foot="Hazır";}
        SetText(clientBadge,badge);SetText(stateTitle,title);SetText(stateDescription,description);SetText(footer,"●   "+foot);
        if(state!=connectionState){
            connectionState=state;ColorState();
            if(state=="verified")status.Text="Oyun trafiği proxy üzerinden geçiyor.";
            else if(state=="error")status.Text="Proxy hatası: "+traffic.LastError+".";
            else if(state=="waiting"&&!starting)status.Text=ReadyText;
        }
        changeProxy.Enabled=proxies.Enabled;
    }
    void ColorState(){
        Color ink=connectionState=="verified"?Color.FromArgb(38,190,140):connectionState=="error"?Color.FromArgb(226,86,86):Palette.Gold;
        stateIcon.Ink=ink;stateIcon.Symbol=connectionState=="verified"?"shield-check":"shield";clientBadge.ForeColor=ink;clientBadge.BackColor=Palette.Tint(Palette.Card,ink,.16f);((PremiumBadge)clientBadge).Symbol=connectionState=="verified"?"check-circle":"help";stateIcon.Invalidate();clientBadge.Invalidate();
    }
    void ApplyTheme(){
        bool light=theme.SelectedIndex==1;Palette.Background=light?Color.FromArgb(236,239,241):Color.FromArgb(13,20,26);Palette.Card=light?Color.FromArgb(252,252,250):Color.FromArgb(23,32,40);Palette.Field=light?Color.FromArgb(245,247,246):Color.FromArgb(16,24,31);Palette.Border=light?Color.FromArgb(178,189,194):Color.FromArgb(49,64,77);Palette.Text=light?Color.FromArgb(32,41,48):Color.FromArgb(234,238,249);Palette.Muted=light?Color.FromArgb(88,104,116):Color.FromArgb(157,173,193);Palette.Gold=designAccent=="Turquoise"?Color.FromArgb(20,211,204):designAccent=="Purple"?Color.FromArgb(151,121,237):designAccent=="Blue"?Color.FromArgb(70,158,248):Color.FromArgb(232,190,104);
        ThemeTree(this);foreach(var field in new PremiumCard[]{gameField,ipField,searchField,previewInput,appearancePreview})field.FillColor=Palette.Field;noticeCard.FillColor=light?Color.FromArgb(255,244,216):Color.FromArgb(43,34,18);settingsNotice.FillColor=light?Color.FromArgb(225,244,234):Color.FromArgb(14,39,36);foreach(var line in rules)line.BackColor=Palette.Border;brandMark.Ink=Palette.Gold;brand.ForeColor=Palette.Gold;brandSub.ForeColor=Palette.Muted;versionBadge.ForeColor=Palette.Muted;clientBadge.ForeColor=Palette.Gold;clientBadge.BackColor=light?Color.FromArgb(252,241,212):Color.FromArgb(49,39,19);stateIcon.Ink=Palette.Gold;settingsIcon.Ink=appearanceIcon.Ink=applicationIcon.Ink=folderIcon.Ink=privacyIcon.Ink=Palette.Gold;noticeIcon.Ink=Palette.Gold;
        foreach(var label in new Label[]{filePath,fileHint,stateDescription,settingsSub,logFolderSub,logFolderPath,updateHint,logsSub,privacy,logCount,previewPlaceholder,footer,footerRight})label.ForeColor=Palette.Muted;
        status.ForeColor=Palette.Gold;for(int i=0;i<swatches.Length;i++){swatches[i].Active=designAccent==new string[]{"Gold","Turquoise","Purple","Blue"}[i];swatches[i].Invalidate();}
        logGrid.BackgroundColor=Palette.Field;logGrid.GridColor=Palette.Border;logGrid.ColumnHeadersDefaultCellStyle.BackColor=Palette.Card;logGrid.ColumnHeadersDefaultCellStyle.ForeColor=Palette.Muted;logGrid.DefaultCellStyle.BackColor=Palette.Field;logGrid.DefaultCellStyle.ForeColor=Palette.Text;logGrid.DefaultCellStyle.SelectionBackColor=Palette.Tint(Palette.Card,Palette.Gold,.06f);logGrid.DefaultCellStyle.SelectionForeColor=Palette.Text;
        ColorState();Invalidate(true);
    }
    void ThemeTree(Control root){root.ForeColor=Palette.Text;if(root==this||root==header||root==tabs||Array.IndexOf(pages,root)>=0)root.BackColor=Palette.Background;else if(root is PremiumCard)root.BackColor=Palette.Card;else if(root is TextBox||root is ComboBox)root.BackColor=Palette.Field;foreach(Control child in root.Controls)ThemeTree(child);}
    void AppendLogEntries(string text){if(String.IsNullOrEmpty(text))return;logBook.Add(text);logDirty=true;if(!viewPaused&&selectedPage==2)RefreshLogView(false);}
    void SetLogPaused(bool pause){viewPaused=pause;frozenLogs=pause?logBook.Snapshot():null;pauseLogs.Text=pause?"Görünümü Sürdür":"Görünümü Duraklat";pauseLogs.Symbol=pause?"play":"pause";logDirty=true;RefreshLogView(true);}
    void RefreshLogView(bool force){if(logGrid==null||logGrid.IsDisposed||(!force&&selectedPage!=2))return;if(!force&&(viewPaused||(!logDirty&&renderedRevision==logBook.Revision)))return;int previousScroll=logGrid.FirstDisplayedScrollingRowIndex;visibleLogs=LogBook.Filter(viewPaused?frozenLogs:logBook.Snapshot(),search.Text,levelFilter.SelectedIndex<=0?"":levelFilter.SelectedItem.ToString());logGrid.RowCount=visibleLogs.Count;for(int i=0;i<logGrid.Rows.Count;i++)logGrid.Rows[i].Height=(int)((visibleLogs[i].Id==expandedLog?150:52)*layoutScale);if(autoScroll.Checked&&visibleLogs.Count>0)logGrid.FirstDisplayedScrollingRowIndex=visibleLogs.Count-1;else if(previousScroll>=0&&visibleLogs.Count>0)logGrid.FirstDisplayedScrollingRowIndex=Math.Min(previousScroll,visibleLogs.Count-1);logCount.Text=visibleLogs.Count+" kayıt gösteriliyor"+(viewPaused?" · Duraklatıldı":"");renderedRevision=logBook.Revision;logDirty=false;logGrid.Invalidate();}
    void PaintLogCell(object sender,DataGridViewCellPaintingEventArgs e){
        if(e.RowIndex==-1){using(var fill=new SolidBrush(Palette.Card))e.Graphics.FillRectangle(fill,e.CellBounds);using(var pen=new Pen(Palette.Border))e.Graphics.DrawLine(pen,e.CellBounds.Left,e.CellBounds.Bottom-1,e.CellBounds.Right,e.CellBounds.Bottom-1);var bounds=e.CellBounds;int padding=(int)((e.ColumnIndex==0?62:28)*layoutScale);bounds.X+=padding;bounds.Width-=padding;TextRenderer.DrawText(e.Graphics,e.Value==null?"":e.Value.ToString(),DFont(20,false),bounds,Palette.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);e.Handled=true;return;}
        if(e.RowIndex<0||e.RowIndex>=visibleLogs.Count)return;var row=visibleLogs[e.RowIndex];e.PaintBackground(e.ClipBounds,true);
        if(e.ColumnIndex==1){Color color=row.Level=="UYARI"?Palette.Gold:row.Level=="HATA"?Palette.Red:Palette.Turquoise;var rect=new Rectangle(e.CellBounds.X+(int)(28*layoutScale),e.CellBounds.Y+(int)(10*layoutScale),(int)(70*layoutScale),(int)(31*layoutScale));e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var path=RoundedPanel.Shape(rect,(int)(7*layoutScale)))using(var brush=new SolidBrush(Palette.Tint(Palette.Field,color,.12f)))using(var pen=new Pen(Palette.Tint(Palette.Field,color,.7f))){e.Graphics.FillPath(brush,path);e.Graphics.DrawPath(pen,path);}TextRenderer.DrawText(e.Graphics,row.Level,DFont(17,true),rect,color,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}
        else{int inset=(int)((e.ColumnIndex==0?62:28)*layoutScale);var rect=new Rectangle(e.CellBounds.X+inset,e.CellBounds.Y+(int)(10*layoutScale),Math.Max(1,e.CellBounds.Width-inset-8),(int)(32*layoutScale));TextRenderer.DrawText(e.Graphics,e.ColumnIndex==0?row.Time:row.Message,logGrid.DefaultCellStyle.Font,rect,Palette.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);if(e.ColumnIndex==0&&(row.Level=="UYARI"||row.Level=="HATA"||row.Id==expandedLog))Symbols.Draw(e.Graphics,row.Id==expandedLog?"chevron":"caret",new RectangleF(e.CellBounds.X+16*layoutScale,e.CellBounds.Y+14*layoutScale,20*layoutScale,20*layoutScale),Palette.Gold);}
        e.Paint(e.ClipBounds,DataGridViewPaintParts.Border);e.Handled=true;
    }
    void PaintLogDetails(object sender,DataGridViewRowPostPaintEventArgs e){if(e.RowIndex>=visibleLogs.Count||visibleLogs[e.RowIndex].Id!=expandedLog)return;var row=visibleLogs[e.RowIndex];var rect=new Rectangle(e.RowBounds.X+(int)(56*layoutScale),e.RowBounds.Y+(int)(58*layoutScale),e.RowBounds.Width-(int)(96*layoutScale),(int)(80*layoutScale));e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var shape=RoundedPanel.Shape(rect,(int)(9*layoutScale)))using(var fill=new SolidBrush(Palette.Field))using(var pen=new Pen(Palette.Border)){e.Graphics.FillPath(fill,shape);e.Graphics.DrawPath(pen,shape);}TextRenderer.DrawText(e.Graphics,"Ayrıntı:",DFont(18,true),new Rectangle(rect.X+(int)(18*layoutScale),rect.Y+(int)(8*layoutScale),rect.Width-36,(int)(25*layoutScale)),Palette.Text,TextFormatFlags.NoPadding);TextRenderer.DrawText(e.Graphics,row.Detail,MonoFont(),new Rectangle(rect.X+(int)(18*layoutScale),rect.Y+(int)(37*layoutScale),rect.Width-(int)(36*layoutScale),(int)(34*layoutScale)),Palette.Muted,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);}
    void RemoveProxy(ListBox list){
        int index=list.SelectedIndex;if(!proxies.Enabled||index<0)return;
        if(MessageBox.Show(this,list.Items[index]+" listeden silinsin mi?","NiyaziSUGAR Proxy",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        int selected=proxies.SelectedIndex;proxyLoading=true;
        try{proxies.Items.RemoveAt(index);list.Items.RemoveAt(index);ClientTabs.ProxyRemoved(preferences,index,proxies.Items.Count);proxies.SelectedIndex=Math.Min(selected>index?selected-1:selected,proxies.Items.Count-1);list.SelectedIndex=Math.Min(index,list.Items.Count-1);}
        finally{proxyLoading=false;}
        SaveProxies();Persist();UpdateConnectionDetails();if(index==selected){ResetProxyProbe();ResetTraffic();}
    }
    void ShowProxyList(){using(var dialog=new Form{Text="NiyaziSUGAR · Proxy Listesi",ClientSize=new Size(600,430),StartPosition=FormStartPosition.CenterParent,BackColor=Palette.Background,ForeColor=Palette.Text}){var list=new ListBox{Dock=DockStyle.Fill,BackColor=Palette.Field,ForeColor=Palette.Text,Font=new Font("Segoe UI",12),BorderStyle=BorderStyle.None};foreach(var item in proxies.Items)list.Items.Add(item);if(proxies.SelectedIndex>=0)list.SelectedIndex=proxies.SelectedIndex;var panel=new Panel{Dock=DockStyle.Bottom,Height=62,BackColor=Palette.Card};var choose=Button(panel,"Seç","check","primary",delegate{if(proxies.Enabled&&list.SelectedIndex>=0){proxies.SelectedIndex=list.SelectedIndex;dialog.Close();}});choose.SetBounds(430,12,150,40);choose.Enabled=proxies.Enabled;var remove=Button(panel,"Sil","","danger",delegate{RemoveProxy(list);});remove.SetBounds(20,12,120,40);remove.Enabled=proxies.Enabled;list.DoubleClick+=delegate{choose.PerformClick();};dialog.Controls.Add(list);dialog.Controls.Add(panel);dialog.ShowDialog(this);}}
    void ShowTcpTest(){
        var proxy=proxies.SelectedItem as ProxyItem;if(proxy==null){Error(new Exception("Önce bir proxy seçin."));return;}
        using(var dialog=new Form{Text="NiyaziSUGAR · TCP Testi",ClientSize=new Size(600,470),StartPosition=FormStartPosition.CenterParent,BackColor=Palette.Background,ForeColor=Palette.Text,Font=new Font("Segoe UI",10),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            dialog.Controls.Add(new Label{Text="Sunucuya doğrudan ve "+proxy+" üzerinden bağlanmayı karşılaştırır.\nOyun hesabı veya oyun verisi gönderilmez. Hedefler (IP:PORT, her satıra bir):",Bounds=new Rectangle(20,14,560,44)});
            var targets=new TextBox{Multiline=true,Bounds=new Rectangle(20,62,560,76),BackColor=Palette.Field,ForeColor=Palette.Text,BorderStyle=BorderStyle.FixedSingle,Text=String.IsNullOrWhiteSpace(preferences.TestTargets)?TcpComparison.Alpar2:preferences.TestTargets};
            var report=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Bounds=new Rectangle(20,200,560,250),BackColor=Palette.Field,ForeColor=Palette.Text,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Consolas",10),Text="Varsayılan hedefler ALPAR2 sunucularıdır; kendi sunucunuzu yazabilirsiniz."};
            PremiumButton run=null;run=Button(dialog,"Karşılaştır","refresh","primary",async delegate{
                try{
                    var list=TcpComparison.Parse(targets.Text);preferences.TestTargets=targets.Text;Persist();run.Enabled=false;report.Text="Ölçülüyor… (en çok 15 saniye)";
                    string result=await TcpComparison.Run(proxy,list);Log("TCP testi · proxy "+proxy+Environment.NewLine+result);if(dialog.IsDisposed)return;report.Text=result+"\r\nBağlantı açılması oyuna girişin çalıştığını kanıtlamaz.";
                }catch(Exception ex){if(!dialog.IsDisposed)report.Text=ex.Message;}
                finally{if(!dialog.IsDisposed)run.Enabled=true;}
            });run.SetBounds(400,148,180,40);
            dialog.Controls.Add(targets);dialog.Controls.Add(report);dialog.ShowDialog(this);
        }
    }
    protected override void Dispose(bool disposing){if(disposing){if(logTimer!=null)logTimer.Dispose();fieldTips.Dispose();}base.Dispose(disposing);if(disposing)foreach(var font in designFonts.Values)font.Dispose();}
}
