#if TEST
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
namespace PulsePort {
partial class Shell {
    static int count;
    int dialogCount;
    string dialogTime,dialogTitle;
    bool dialogCentered;
    void PrepareTestDialog(Window dialog, PortNotice failure){
        dialog.Opacity=0;
        dialog.ShowActivated=false;
        dialog.Loaded+=(sender,e)=>{
            dialogCount++;dialogTime=failure.Value;dialogTitle=failure.Heading;
            dialogCentered=dialog.Owner==this && dialog.WindowStartupLocation==WindowStartupLocation.CenterOwner;
            dialog.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                var origin=PointToScreen(new Point(ActualWidth/2,ActualHeight/2));
                var center=dialog.PointToScreen(new Point(dialog.ActualWidth/2,dialog.ActualHeight/2));
                dialogCentered &= Math.Abs(center.X-origin.X)<=1 && Math.Abs(center.Y-origin.Y)<=1;
                Console.WriteLine($"Dialog center offset (px) {center-origin}");
                dialog.Close();
            }));
        };
    }
    static SerialLink Fixture()=>new SerialLink("COM9999",115200,8,System.IO.Ports.Parity.None,System.IO.Ports.StopBits.One,false,false);
    // Test-only fixture. No device is opened and no response is generated on write.
    static Block Rx(string value)=>new Block(false,Encoding.UTF8.GetBytes(value+"\r\n"));
    static void LoadTestData(Shell w,int samples){
        w.ports.Text="COM99";
        w.link=Fixture();
        w.writePort=(port,data)=>port.Push(new Block(true,data));
        w.Started();
        w.Append(new[]{
            Rx("\u001b[1;36mUART log  /  sensor node\u001b[0m  v2.6.1"),
            Rx("\u001b[32mI (0120) cpu:\u001b[0m boot complete, flash 8 MB, heap 281 KiB"),
            Rx("\u001b[32mI (0342) i2c:\u001b[0m SHT31 found at 0x44"),
            Rx("\u001b[33mW (0580) wifi: weak signal, retrying (1/3)\u001b[0m"),
            Rx("\u001b[32mI (1240) wifi:\u001b[0m connected to Lab-2G   192.168.4.12"),
            Rx("\u001b[32mI (1460) mqtt:\u001b[0m subscribed to lab/node07/cmd"),
            Rx("\u001b[35m[UART]\u001b[0m ready"),
            new Block(true,Encoding.ASCII.GetBytes("AT\r\n")),Rx("\u001b[92mOK\u001b[0m")
        });
        for(int i=0;i<samples;i++)w.Append(new[]{Rx("\u001b[36m[DATA]\u001b[0m temp=24."+i+"  humidity=53."+i+"  rssi=-57  vbat=3.78")});
    }
    static void FlushWrite(Shell w){
        var watch=System.Diagnostics.Stopwatch.StartNew();
        while(w.sending && watch.ElapsedMilliseconds<2000)
            w.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{}));
        w.Tick();
    }
    static void WaitForClose(Shell shell){
        var watch=System.Diagnostics.Stopwatch.StartNew();
        while(shell.changing&&watch.ElapsedMilliseconds<2500)
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{}));
        Verify(!shell.changing&&!shell.Online,"cleanup completed");
    }
    static void ClickColor(Shell w,string key){
        var box=w.colorList.Children.OfType<CheckBox>().First(c=>(string)c.Tag==key);
        box.IsChecked=box.IsChecked!=true;
        box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
    }
    static void ColorTests(){
        var w=new Shell(true);
        LoadTestData(w,6);
        w.Snapshot("before-color");
        w.PreparePalette();
        Verify(w.counts["#54DE99"]==4&&w.counts["#43D3DD"]==7&&w.counts[LogLine.PlainTx]==1,"count lines per foreground, excluding timestamps and direction marks");
        ClickColor(w,"#54DE99");
        Verify(w.term.Model.Lines.Count==4&&w.term.Model.Lines[0].ToString().Contains("boot complete"),"mixed color whole line retains plain text");
        ClickColor(w,"#F6CB6B");
        Verify(w.term.Model.Lines.Count==5,"multiple colors use OR, one row per match");
        w.Snapshot("filtered");
        w.PreparePalette();
        var menu=w.colorMenu;
        menu.Measure(new Size(326,double.PositiveInfinity));
        int height=(int)Math.Ceiling(menu.DesiredSize.Height);
        menu.Arrange(new Rect(0,0,326,height));menu.UpdateLayout();
        var pic=new RenderTargetBitmap(326,height,96,96,PixelFormats.Pbgra32);
        pic.Render(menu);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(pic));
        using(var f=File.Create("bin/color-menu.png"))enc.Save(f);
        w.search.Text="wifi";w.Lookup();Verify(w.hits.Text=="1 / 2","search respects filtered rows");
        w.onlyMatching.IsChecked=true;w.onlyMatching.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        Verify(w.term.Model.Lines.First().ToString()=="I (0120) cpu:"&&w.hits.Text=="1 / 2","extract only matching colored characters");
        w.search.Clear();w.Lookup();
        w.ChangeTheme();w.Snapshot("only-color");
        Verify(w.term.Model.Lines.Count==5&&w.selectedColors.Count==2,"theme change retains selection");
        w.filter.SelectedIndex=2;
        Verify(w.term.Model.Lines.Count==0&&w.empty.Visibility==Visibility.Visible,"direction and color filters intersect");
        w.filter.SelectedIndex=0;
        w.viewMode.Set(true);Verify(!w.colorButton.IsEnabled&&w.term.Model.Lines.Count>5,"HEX bypasses color filter");
        w.viewMode.Set(false);
        w.colors.IsChecked=false;w.Rebuild();Verify(w.term.Model.Lines.Count>5&&!w.colorButton.IsEnabled,"plain text bypasses filter");
        w.colors.IsChecked=true;w.Rebuild();Verify(w.term.Model.Lines.Count==5,"restore selection when color returns");
        w.colorClear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Verify(!w.Filtering&&w.term.Model.Lines.Count==w.term.Model.Raw.Count&&w.term.Model.Lines.Count>5,"reset restores full history");
        w.ChangeTheme();
        w.Clear();
        void Feed(string text)=>w.Append(new[]{new Block(false,Encoding.UTF8.GetBytes(text))});
        Feed("normal\r\n[ERROR] first\r\nW warning\r\nOK\r\n\u001b[31mRED\u001b[0m: normal \u001b[31m123\u001b[0m\r\n");
        w.PreparePalette();
        Verify(w.counts[LogLine.ErrorInk]==1&&w.counts[LogLine.WarningInk]==1&&w.counts[LogLine.OkInk]==1&&w.counts["#FF707E"]==1,"auto levels and repeated ANSI color counted once per row");
        ClickColor(w,"#FF707E");
        Feed("hidden line\r\nbefore \u001b[3");
        Verify(w.term.Model.Lines.Count==1,"incomplete escape stays hidden");
        Feed("1m红色\u001b[0m after\r\n");
        Verify(w.term.Model.Lines.Last().ToString()=="before 红色 after","split escape reveals matching unfinished line");
        w.onlyMatching.IsChecked=true;w.ApplyColorFilter();
        Verify(w.term.Model.Lines.First().ToString()=="RED123"&&w.term.Model.Lines.Last().ToString()=="红色","multiple styled runs extract in order");
        w.term.SelectAll();
        Verify(w.term.SelectedText()=="RED123"+Environment.NewLine+"红色","copy uses visible text only");
        w.WriteExport("bin/color.txt",false);w.WriteExport("bin/raw.bin",true);
        Verify(File.ReadAllLines("bin/color.txt").Length==2&&File.ReadAllText("bin/color.txt").Contains("RED123")&&!File.ReadAllText("bin/color.txt").Contains("normal"),"TXT export follows filter");
        Verify(File.ReadAllBytes("bin/raw.bin").SequenceEqual(w.history.Items.SelectMany(b=>b.Data)),"BIN export retains original bytes");
        w.Pause();Feed("\u001b[31mLIVE\u001b[0m\r\n");
        Verify(w.term.Model.Lines.Count==2,"paused display remains frozen under filter");
        w.Pause();Verify(w.term.Model.Lines.Count==3,"resume filters queued lines");
        w.ResetFilter();
        Feed("\u001b[38;2;3;42;200mRGB\u001b[0m \u001b[38;5;196m256\u001b[0m \u001b[44mBG\u001b[0m\r\n");
        w.PreparePalette();
        Verify(w.counts.ContainsKey("#032AC8")&&w.counts.ContainsKey("#FF0000")&&!w.counts.ContainsKey("#679FFF"),"truecolor and ANSI 256, excluding background colors");
        ClickColor(w,"#032AC8");w.onlyMatching.IsChecked=true;w.ApplyColorFilter();
        Verify(w.term.Model.Lines.Single().ToString()=="RGB","precise truecolor selection");
        w.Clear();Feed("\u001b[38;2;3;42;200mNEW\r\n");
        Verify(w.term.Model.Lines.Single().ToString()=="NEW","filter survives terminal clear");
        w.Started();w.ToggleConnect();WaitForClose(w);Verify(!w.Filtering&&w.selectedColors.Count==0,"new session starts unfiltered");
    }
    static void FaultTests(){
        var w=new Shell(true);
        var dt=new DateTimeOffset(2026,12,16,15,42,37,816,TimeSpan.FromHours(8));
        var probe=Fixture();
        probe.CheckPresence(true,dt);probe.CheckPresence(false,dt);probe.CheckPresence(true,dt.AddMilliseconds(350));
        probe.DriverFailure(new TimeoutException("超时"));
        Verify(probe.Fault==null,"temporary enumeration miss and send timeout do not disconnect");
        probe.CheckPresence(false,dt);probe.CheckPresence(false,dt.AddMilliseconds(350));
        Verify(probe.Fault?.At==dt,"missing COM uses first observation time");
        probe.Close();
        int alerts=0;LinkFailure noticed=null;
        w.PresentFailure=f=>{alerts++;noticed=f;};
        var normal=Fixture();w.link=normal;
        w.ToggleConnect();WaitForClose(w);
        normal.DriverFailure(new IOException("关闭端口后到达的错误"));w.Tick();
        Verify(alerts==0&&normal.Fault==null,"manual close ignores late driver errors");
        var conn=Fixture();w.link=conn;w.Started();w.cycling=true;
        conn.Push(new Block(false,Encoding.UTF8.GetBytes("final line\r\n")));
        conn.ReportFailure("设备已移除，串口通信中断。",dt);
        conn.ReportFailure("secondary error",dt.AddSeconds(10));
        w.Tick();w.Tick();WaitForClose(w);w.Tick();
        Verify(alerts==1&&!w.cycling&&noticed.Port=="COM9999"&&noticed.Reason=="设备已移除，串口通信中断。","single alert for first fault, cycle stopped");
        Verify(noticed.Timestamp=="2026-12-16 15:42:37.816 +08:00","millisecond disconnect time and timezone");
        Verify(w.term.Model.Lines.Last().ToString()=="final line","last buffered RX preserved");
        var sample=new LinkFailure("COM7",noticed.Reason,dt);
        var card=w.FailureCard(sample,()=>{});
        void Capture(string name){
            card.Measure(new Size(492,double.PositiveInfinity));
            int h=(int)Math.Ceiling(card.DesiredSize.Height);
            card.Arrange(new Rect(0,0,492,h));card.UpdateLayout();
            var pic=new RenderTargetBitmap(492,h,96,96,PixelFormats.Pbgra32);
            pic.Render(card);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(pic));
            using(var f=File.Create("bin/"+name+".png"))enc.Save(f);
        }
        Capture("disconnect");w.ChangeTheme();Capture("disconnect-day");w.ChangeTheme();
        int notices=0; PortNotice notice=null;
        w.PresentNotice=n=>{notice=n;notices++;};
        void ClickRefresh()=>w.refresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.scanPorts=()=>new[]{"COM7","COM3"};
        w.RefreshPorts(false);w.RefreshPorts(false);
        Verify(notices==0,"initial and background scans stay silent");
        w.ports.SelectedItem="COM7";
        ClickRefresh();
        Verify(notices==0&&w.ports.Items.Count==2&&w.ports.Text=="COM7","unchanged list silent, valid selection retained");
        w.scanPorts=()=>new[]{"com7"," COM10 ","COM3","COM7","  "};ClickRefresh();
        Verify(notices==0&&w.ports.Items.Cast<string>().SequenceEqual(new[]{"COM3","COM7","COM10"})&&w.ports.SelectedIndex==1,"immediate refresh adds and sorts available ports without popup");
        w.scanPorts=()=>new[]{"COM10","COM3"};ClickRefresh();
        Verify(notices==0&&w.ports.Text=="COM3"&&w.ports.SelectedIndex==0,"missing selection falls back to first available port");
        w.ports.Text="COM888";ClickRefresh();
        Verify(notices==0&&w.ports.Text=="COM3","manual refresh fixes a stale editable selection");
        w.scanPorts=()=>throw new IOException("扫描失败");w.RefreshPorts(false);ClickRefresh();
        Verify(notices==0&&w.ports.Items.Count==2&&w.notice.Text.Contains("扫描失败"),"scan error preserves previous choices and uses nonmodal status");
        w.scanPorts=()=>new string[0];w.RefreshPorts(false);
        Verify(notices==0&&w.ports.Items.Count==0&&w.ports.Text=="","background removal updates silently");
        ClickRefresh();
        Verify(notices==1&&notice.Heading=="未检测到可用串口"&&w.ports.SelectedIndex==-1,"only explicit empty refresh opens modal");
        card=w.NoticeCard(notice,()=>{});Capture("refresh");
        w.ToggleConnect();Verify(notices==2&&notice.Heading=="打开串口失败","no port open validation");
        w.scanPorts=()=>new[]{"COM7"};ClickRefresh();
        Verify(notices==2&&w.ports.Text=="COM7"&&w.ports.SelectedIndex==0,"available port restores silently on refresh");
        w.ports.Text="COM7";w.baud.Text="115200";w.openPort=conn=>throw new UnauthorizedAccessException("串口正在被其他程序占用。");
        w.ToggleConnect();WaitForClose(w);
        Verify(notices==3&&notice.Heading=="打开串口失败"&&notice.Value.Contains("COM7")&&notice.Message.Contains("占用"),"async driver open failure includes port and cause");
        w.ChangeTheme();card=w.NoticeCard(notice,()=>{});Capture("open-failed");w.ChangeTheme();
    }
    static void Verify(bool value,string description){
        if(!value)throw new Exception("FAILED: "+description);
        Console.WriteLine("PASS "+description);count++;
    }
    void Snapshot(string name,int width=1340,int height=830){
        Resize(width,height);
        root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
        var pic=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        pic.Render(root);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(pic));
        using(var f=File.Create("bin/"+name+".png"))enc.Save(f);
    }
    public static void Test(){
        System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
        var ascii=Encoding.ASCII.GetBytes("123456789");
        string[] expected={"","37 4B","29 B1","26 39 F4 CB","DD","31","23"};
        for(int i=1;i<7;i++)Verify(Wire.Show(Wire.Sum(ascii,i))==expected[i],Wire.Checks[i]);
        Verify(Wire.Show(Wire.Packet("0x01, 03-00 00 00 0a",true,"UTF-8",1,1))=="01 03 00 00 00 0A C5 CD 0D 0A","CRC before CRLF");
        bool failed=false;try{Wire.Hex("F 0w");}catch(FormatException){failed=true;}Verify(failed,"malformed hex");
        foreach(string cs in new[]{"GB18030","GBK","UTF-8"}){
            var t=new Transcript(false,cs,true,0);
            foreach(var b in Wire.Codec(cs).GetBytes("\u001b[38;2;1;2;3m测试\u001b[0m!\r\nOK"))t.Feed(new Block(false,new byte[]{b}));
            Verify(t.Lines.Count==2&&t.Lines[0].ToString()=="测试!"&&t.Lines[0].Styles.First().Fg=="#010203"&&t.Lines[1].ToString()=="OK",cs+" fragmented ANSI and CRLF");
        }
        var q=new History();for(int j=0;j<600;j++)q.Add(new Block(false,new byte[4096]));
        Verify(q.Bytes<=2097152&&q.Evicted+q.Bytes==600*4096,"bounded cache");
        var h=new Transcript(true,"ASCII",false,1);h.Feed(new Block(true,ascii));h.Feed(new Block(false,ascii));h.Feed(new Block(false,ascii));
        Verify(h.Lines.Count==2&&h.Lines[1].ToString()=="38 39","RX filter and hex boundary");
        var w=new Shell(true);
        w.Snapshot("empty");
        w.Tick();w.SendOnce();w.Repeat();
        Verify(!w.Online&&!w.send.IsEnabled&&!w.cycling&&w.rx==0&&w.tx==0&&w.term.Model.Lines.Count==0,"disconnected startup has no output or send path");
        LoadTestData(w,8);
        w.Fill(w.pref.Commands[1]);
        w.Snapshot("terminal");w.Snapshot("small",1024,630);
        var before=w.term.Model;var beforeRx=w.rx;
        w.themeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.Snapshot("day");
        Verify(w.pref.Light&&w.root.Background.ToString()=="#FFFFFFFF"&&w.editor.Background.ToString()=="#FFFFFFFF","day theme across page and editor");
        Verify(before==w.term.Model&&beforeRx==w.rx&&w.editor.Text=="AT+GMR"&&w.Online,"theme preserves session and draft");
        Verify(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(w.pref).Contains("\"Light\":true"),"light preference persisted in config format");
        Verify(w.configuration.TranslatePoint(new Point(0,0),w.root).X<25&&w.configuration.TranslatePoint(new Point(0,0),w.root).Y>480,"configuration anchored lower left");
        w.ChangeTheme();w.Snapshot("night");
        Verify(!w.pref.Light&&w.editor.Background.ToString()=="#FF0C1420","night theme restored");
        Verify(w.rx>0&&w.tx==4&&w.pages.Children.Count==2,"serial fixture and two-page navigation");
        w.search.Text="TEMP";w.Lookup();Verify(w.hits.Text=="1 / 8","search case folding");
        w.term.Next(-1);Verify(w.hits.Text=="8 / 8","previous wraps");
        w.regex.IsChecked=true;w.search.Text="[";w.Lookup();Verify(w.hits.Text=="表达式错误","regex validation");
        w.search.Text="";w.Lookup();w.term.Bottom();
        w.Pause();int n=w.term.Model.Lines.Count;w.Append(new[]{Rx("more data")});
        Verify(w.term.Model.Lines.Count==n,"pause");w.Pause();Verify(w.term.Model.Lines.Count==n+1,"resume");
        w.viewMode.Set(true);Verify(w.term.Model.Lines[0].ToString().StartsWith("1B 5B")&&!w.sendMode.On,"independent HEX");
        w.regex.IsChecked=false;
        w.search.Text=w.term.Model.Lines[0].ToString().Substring(42)+" "+w.term.Model.Lines[1].ToString().Substring(0,8);
        w.Lookup();Verify(w.hits.Text=="1 / 1","hex search over two rows");w.Snapshot("hex");
        w.search.Clear();w.Lookup();w.viewMode.Set(false);
        long rxAtSend=w.rx;
        w.SendOnce();FlushWrite(w);
        Verify(w.tx==12&&w.rx==rxAtSend&&w.term.Model.Lines.Last().Tx&&w.term.Model.Lines.Last().ToString()=="AT+GMR","write emits TX with no automatic reply");
        w.Fill(w.pref.Commands.Last());Verify(Wire.Show(w.Payload())=="01 03 00 00 00 02 C4 0B","macro byte output");
        w.Snapshot("hex-editor");
        Verify(new System.Windows.Documents.TextRange(w.preview.ContentStart,w.preview.ContentEnd).Text.Contains("C4 0B")&&w.byteCount.Text=="8 B","HEX preview includes CRC");
        w.ChangeTheme();w.Snapshot("hex-editor-day");
        w.editor.Clear();w.Snapshot("hex-empty");
        Verify(!w.send.IsEnabled&&!w.repeatBtn.IsEnabled&&w.placeholder.Text.Contains("01 03"),"HEX empty guide");
        w.editor.Text="01030000000a";w.checksum.SelectedIndex=0;
        var original=w.Payload();
        w.formatBytes.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Verify(w.editor.Text=="01 03 00 00 00 0A"&&w.Payload().SequenceEqual(original),"group pairs preserves bytes");
        w.editor.Text="0x01, 0x02 FF";w.endMode.SelectedIndex=1;
        Verify(new System.Windows.Documents.TextRange(w.preview.ContentStart,w.preview.ContentEnd).Text.Contains("0D 0A")&&w.byteCount.Text=="5 B"&&w.send.IsEnabled,"prefixed HEX and CRLF");
        w.editor.Text="01 03 0";w.Snapshot("hex-warning");
        Verify(!w.send.IsEnabled&&!w.repeatBtn.IsEnabled&&new System.Windows.Documents.TextRange(w.preview.ContentStart,w.preview.ContentEnd).Text.Contains("第 3 个字节"),"odd nibble blocks sending");
        long oldTx=w.tx;w.SendOnce();w.Repeat();Verify(w.tx==oldTx&&!w.cycling,"blocked invalid send and repeat");
        w.editor.Text="00 QF";
        Verify(new System.Windows.Documents.TextRange(w.preview.ContentStart,w.preview.ContentEnd).Text.Contains("第 4 个字符")&&!w.formatBytes.IsEnabled,"invalid digit feedback");
        w.sendMode.Set(false);Verify(w.send.IsEnabled&&w.hexBar.Visibility==Visibility.Collapsed,"back to text mode");
        w.ChangeTheme();w.Fill(w.pref.Commands.Last());
        w.Repeat();FlushWrite(w);Verify(w.cycling&&w.tx>=20,"cyclic send fixture");w.Repeat();w.toast.Visibility=Visibility.Collapsed;
        w.ShowPage(1);w.Snapshot("library");
        w.ShowPage(0);w.root.UpdateLayout();
        var clearPos=w.clearOutput.TranslatePoint(new Point(),w.root);
        var logPos=w.loadFile.TranslatePoint(new Point(),w.root);
        Verify(w.configuration.IsAncestorOf(w.clearOutput)&&clearPos.X<480&&clearPos.Y>680&&Math.Abs(clearPos.Y-logPos.Y)<2,"clear action anchored in bottom left serial panel");
        var draft=w.editor.Text;var rxBefore=w.rx;var txBefore=w.tx;
        w.clearOutput.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Verify(w.term.Model.Lines.Count==0&&w.history.Bytes==0&&w.editor.Text==draft&&w.rx==rxBefore&&w.tx==txBefore&&w.Online,"clear output keeps draft, counters and session");
        w.Append(new[]{Rx("more data")});Verify(w.term.Model.Lines.Count>0,"terminal still receives after clearing");
        w.ToggleConnect();WaitForClose(w);Verify(!w.Online&&!w.cycling,"disconnect");
        w.Clear();Verify(w.term.Model.Lines.Count==0&&w.history.Bytes==0,"clear");
        var legacy=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Preferences>("{\"Flow\":3,\"Baud\":\"9600\"}");
        Verify(legacy.Baud=="9600"&&!new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(legacy).Contains("\"Flow\""),"legacy settings ignore obsolete handshake option");
        var cfg=new System.Web.Script.Serialization.JavaScriptSerializer();
        var restored=cfg.Deserialize<Preferences>(cfg.Serialize(w.pref));
        Verify(restored.Commands.Count==6&&restored.Commands.Last().Hex,"persist macro settings");
        var serial=new SerialLink("COM9999",115200,8,System.IO.Ports.Parity.None,System.IO.Ports.StopBits.One,false,false);
        var binary=Enumerable.Range(0,256).Select(v=>(byte)v).ToArray();
        serial.Record("bin/roundtrip.bin");serial.Push(new Block(false,binary));serial.Push(new Block(true,ascii));serial.Push(new Block(false,ascii));serial.Record(null);
        Verify(serial.Drain().Count==3&&serial.RX==265&&serial.TX==9,"serial buffering fixture");
        serial.Close();
        Verify(File.ReadAllBytes("bin/roundtrip.bin").SequenceEqual(binary.Concat(ascii)),"raw record excludes TX");
        w.ReadLog("bin/roundtrip.bin");
        Verify(w.viewMode.On&&w.rx==265&&w.term.Model.Lines[15].ToString().EndsWith("FD FE FF"),"read binary file offline");
        w.Snapshot("binary");
        var text=Encoding.UTF8.GetBytes("温度=23.4\r\n1.2,3.5\r\n");
        File.WriteAllBytes("bin/io.log",text);w.ReadLog("bin/io.log");
        Verify(w.term.Model.Lines.First().ToString()=="温度=23.4"&&w.term.Model.Lines.Count==2,"offline UTF-8 log");
        var watch=System.Diagnostics.Stopwatch.StartNew();
        w.Clear();w.viewMode.Set(true);
        var stress=new byte[8192];new Random(14).NextBytes(stress);
        for(int j=0;j<275;j++)w.Append(new[]{new Block(false,stress)});
        Verify(w.history.Evicted>0&&w.term.Model.Lines.Count<=20000&&w.history.Bytes<=2097152,"2.15 MiB synthetic input, bounded HEX view");
        Console.WriteLine("Stress elapsed ms "+watch.ElapsedMilliseconds);
        ColorTests();
        FaultTests();
        if(Environment.GetEnvironmentVariable("PULSEPORT_WINDOW_TEST")=="1"){
            var s=new Shell(true){ShowInTaskbar=false,ShowActivated=false,Opacity=0};
            s.Show();s.UpdateLayout();
            Verify(s.IsLoaded&&s.term.ActualHeight>100&&s.baud.Text=="115200"&&!s.Online,"native WPF window and default serial state");
            Verify(!s.send.IsEnabled&&!s.repeatBtn.IsEnabled&&s.clearOutput.IsEnabled,"native disconnected actions");
            LoadTestData(s,2);
            s.colorMenu.Opacity=0;
            s.colorButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
            Verify(s.colorPopup.IsOpen&&s.colorList.Children.Count>=6,"native palette opens with detected swatches");
            ClickColor(s,"#54DE99");Pump();
            Verify(s.term.Model.Lines.Count==4&&s.colorPopup.IsOpen,"native palette applies without closing");
            s.Append(new[]{Rx("\u001b[31mTEST\u001b[0m")});s.RefreshOpenPalette();Pump();
            Verify(s.counts.ContainsKey("#FF707E"),"new color appears while palette is open");
            s.colorPopup.IsOpen=false;s.ResetFilter();Pump();

            s.clearOutput.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Verify(s.Online&&s.history.Bytes==0&&s.configuration.IsAncestorOf(s.clearOutput),"native bottom left action clears without disconnecting");
            s.ToggleConnect();WaitForClose(s);
            Verify(!s.Online&&s.rts.IsEnabled&&!s.send.IsEnabled,"native disconnect and manual line controls");
            s.ChangeTheme();s.UpdateLayout();
            Verify(s.editor.Background.ToString()=="#FFFFFFFF","native theme change");
            s.link=Fixture();s.Started();
            s.link.DriverFailure(new IOException("测试串口已断开"));
            string expectedStamp=s.link.Fault.Timestamp;
            s.Tick();WaitForClose(s);s.Tick();
            Verify(s.dialogCount==1&&s.dialogCentered&&s.dialogTime==expectedStamp,"native modal dialog shown once with driver timestamp");
            s.scanPorts=()=>new[]{"COM7"};
            s.RefreshPorts(false);
            s.refresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Verify(s.dialogCount==1&&s.ports.Text=="COM7","native available list no popup");
            s.scanPorts=()=>new[]{"COM7","COM12"};
            s.refresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Verify(s.dialogCount==1&&s.ports.Items.Contains("COM12"),"native refresh immediately updates combo");
            s.scanPorts=()=>new[]{"COM7","COM16"};
            var dropdown=s.ports.Template.FindName("PART_Popup",s.ports) as System.Windows.Controls.Primitives.Popup;
            if(dropdown?.Child!=null)dropdown.Child.Opacity=0;
            s.ports.IsDropDownOpen=true;
            void Pump(){s.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{}));}
            Pump();
            Verify(s.ports.IsDropDownOpen&&s.ports.Items.Contains("COM16")&&!s.ports.Items.Contains("COM12"),"native dropdown open requests a fresh port list");
            s.scanPorts=()=>new[]{"COM7","COM18"};s.lastRate=DateTime.Now.AddSeconds(-2);s.Tick();Pump();
            Verify(s.ports.IsDropDownOpen&&s.ports.Items.Contains("COM18")&&!s.ports.Items.Contains("COM16")&&s.dialogCount==1,"native open dropdown responds to background changes without modal");
            s.ports.IsDropDownOpen=false;
            s.scanPorts=()=>new string[0];
            s.refresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Verify(s.dialogCount==2&&s.dialogCentered&&s.dialogTitle=="未检测到可用串口"&&s.ports.Items.Count==0,"native empty refresh notice centered on owner");
            s.scanPorts=()=>new[]{"COM7"};s.RefreshPorts(false);
            s.openPort=conn=>throw new UnauthorizedAccessException("模拟端口占用");
            s.ToggleConnect();WaitForClose(s);
            Verify(s.dialogCount==3&&s.dialogCentered&&s.dialogTitle=="打开串口失败","native open failure centered on owner");
            s.Close();
        }
        Console.WriteLine("TOTAL "+count+" passed. No physical port opened.");
    }
}
}
#endif
