using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

sealed class Lighting : Form {
    readonly Headset headset = new Headset();
    readonly Timer timer = new Timer { Interval = 80 };
    readonly Stopwatch clock = Stopwatch.StartNew();
    bool lightingChosen;
    readonly Color bg = Hex(0x101317), card = Hex(0x1d222a), muted = Hex(0xa2adbd), mint = Hex(0x71f8bd);
    readonly Button[] modes = new Button[4];
    readonly string[] names = {"Static","Breathe","Spectrum","Off"};
    readonly int[] colors = {0xff394b,0xff8500,0xffda00,0x00ff00,0x00ffcc,0x00baff,0x0000ff,0x8f3aff,0xff29c0,0xffffff};
    Label status, level, previewText, detail;
    Button output, stereo, surround, laptopMic, jackMic;
    Label audioState, micState;
    readonly Timer audioTimer = new Timer { Interval=4000 };
    readonly Timer bassTimer = new Timer { Interval=80 };
    readonly Stopwatch bassClock = new Stopwatch();
    readonly ToolTip bassTip = new ToolTip();
    System.Media.SoundPlayer bassPlayer;
    MemoryStream bassStream;
    Button testHaptics;
    Button haptics;
    bool hapticKnown, hapticOn;
    int hapticLevel;
    long hapticCheck, hapticDeadline;
    long audioErrorUntil, micErrorUntil;
    bool receiverEnabled;
    Panel preview;
    Color selected = Color.Blue, last = Color.Empty;
    int mode, brightness=100;
    long nextCheck, messageUntil, saveAt, verifyAt, deadline;
    enum SaveState { Idle, Waiting, Saving, Confirmed, Failed, LiveOnly }
    SaveState save;
    bool profileCapable;
    Color fallback = Color.Empty;
    bool Animated { get { return mode==1 || mode==2; } }
    Color UnpluggedColor { get { return Frame(mode==3?3:0,selected,brightness,0); } }
    static Color Hex(int c) { return Color.FromArgb(c>>16,(c>>8)&255,c&255); }
    static string Code(Color c) { return "#" + (c.ToArgb()&0xffffff).ToString("X6"); }
    Label Caption(string text,int x,int y,int width,int size,Color color,bool strong=false) {
        Label l=new Label {Text=text,Left=x,Top=y,Width=width,Height=(int)Math.Ceiling(size*1.45)+1,
            ForeColor=color,Font=new Font("Segoe UI",size,strong?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)};
        Controls.Add(l); return l;
    }
    Button ActionButton(string text,int x,int y,int w,int h,EventHandler click) {
        var b=new Button { Text=text, Left=x, Top=y, Width=w, Height=h, Cursor=Cursors.Hand,
            FlatStyle=FlatStyle.Flat,BackColor=card,ForeColor=Color.White,UseVisualStyleBackColor=false };
        b.FlatAppearance.BorderSize=0;
        // Windows draws disabled text in black on this dark theme.
        b.Paint+=delegate(object sender,PaintEventArgs e) {
            if(b.Enabled || b.Text.Length==0) return;
            e.Graphics.Clear(card);
            TextRenderer.DrawText(e.Graphics,b.Text,b.Font,b.ClientRectangle,muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        b.Click+=click; Controls.Add(b); return b;
    }
    void Pick(Color c) { selected=c; SetMode(mode==1?1:0); }
    void SetMode(int m,bool explicitChoice=true) {
        if(explicitChoice)lightingChosen=true;
        bool wasAnimated=Animated;
        mode=m;
        messageUntil=0;
        for(int i=0;i<modes.Length;i++) {
            modes[i].BackColor=i==m?mint:card;
            modes[i].ForeColor=i==m?bg:Color.White;
        }
        last=Color.Empty;
        if(wasAnimated && !Animated) fallback=Color.Empty;
        Tick(null,EventArgs.Empty);
    }
    static Color Rainbow(double time) {
        double v=(time%12)/2;
        int i=(int)v, a=(int)((v-i)*255), b=255-a;
        switch(i) {
            case 0: return Color.FromArgb(255,a,0);
            case 1: return Color.FromArgb(b,255,0);
            case 2: return Color.FromArgb(0,255,a);
            case 3: return Color.FromArgb(0,b,255);
            case 4: return Color.FromArgb(a,0,255);
            default: return Color.FromArgb(255,0,b);
        }
    }
    static Color Frame(int effect, Color choice, int percent, double time) {
        if(effect==3) return Color.Black;
        var c=effect==2?Rainbow(time):choice;
        double scale=percent/100.0;
        if(effect==1) scale*=0.5+0.5*Math.Cos(Math.PI*time/2);
        return Color.FromArgb((int)Math.Round(c.R*scale),(int)Math.Round(c.G*scale),(int)Math.Round(c.B*scale));
    }
    void QueueSave(long now) {
        fallback=UnpluggedColor;
        save=profileCapable?SaveState.Waiting:SaveState.LiveOnly;
        saveAt=now+850;
    }
    void UpdateProfile(long now) {
        if(fallback.ToArgb()!=UnpluggedColor.ToArgb()) QueueSave(now);
        if(save==SaveState.Waiting && now>=saveAt) {
            if(!headset.BeginStatic(fallback)) { save=SaveState.Failed; return; }
            save=SaveState.Saving;
            verifyAt=clock.ElapsedMilliseconds+1500;
            deadline=verifyAt+5000;
        }
        if(save==SaveState.Saving && now>=verifyAt) {
            if(headset.StaticReady(fallback)) {
                save=SaveState.Confirmed;
                last=fallback;
            } else if(now>=deadline) save=SaveState.Failed;
            else verifyAt=now+350;
        }
    }
    string CableDetail() {
        switch(save) {
            case SaveState.Waiting: case SaveState.Saving:
                return "Saving "+Code(fallback)+" to the headset. Keep USB connected.";
            case SaveState.Confirmed:
                return Animated?"Unplugged color "+Code(fallback)+". Animation needs USB.":
                    "Saved "+Code(fallback)+" on the headset. You can unplug USB.";
            case SaveState.Failed: return "Could not verify the stored color. Try Save again.";
            default: return profileCapable?"Choose a color or effect to start.":"Unverified firmware. Hardware changes blocked.";
        }
    }
    void Tick(object sender,EventArgs e) {
        long now=clock.ElapsedMilliseconds;
        if(now>=nextCheck) {
            nextCheck=now+2500;
            if(!headset.Readable()) {
                headset.Connect();
                last=Color.Empty;
                messageUntil=0;
                receiverEnabled=false;
                save=SaveState.Idle; profileCapable=false;
                hapticKnown=false; hapticCheck=0; strengthDue=0; hapticRetries=0; hapticRetryAt=now+1500;
                if(headset.Connected && !headset.Receiver) {
                    profileCapable=headset.IsClient0106();
                    if(profileCapable) hapticKnown=headset.ReadHaptics(out hapticOn,out hapticLevel);
                    if(lightingChosen && profileCapable) QueueSave(now);
                }
            }
        }
        Color c=Frame(mode,selected,brightness,now/1000.0);
        if(preview.BackColor!=c) { preview.BackColor=c; previewText.Text=Code(c); }
        bool cable=headset.Connected && !headset.Receiver;
        if(cable && lightingChosen && profileCapable && hapticCheck==0) UpdateProfile(now);
        // Never replace a static profile with a volatile frame after saving.
        bool stream=cable && lightingChosen && profileCapable && (save==SaveState.Failed ||
            (Animated && save==SaveState.Confirmed));
        if((stream || receiverEnabled) && last!=c) {
            if(headset.Send(c)) last=c;
            else {
                headset.Dispose(); receiverEnabled=false; cable=false;
                detail.Text="Could not send RGB. Reconnecting...";
                messageUntil=now+2500;
            }
        }
        bool rx=headset.Receiver;
        SetAuxLayout(!headset.Connected);
        if(auxWriteAt!=0 && now>=auxWriteAt)PersistAux();
        UpdateHaptics(cable && profileCapable,now);
        status.ForeColor=cable || receiverEnabled?mint:Hex(0xffb964);
        status.Text=rx?(receiverEnabled?"Sending RGB to receiver":"Receiver detected   /   Preview only"):
            cable?(profileCapable?"Micro-USB   /   Lighting ready":"Micro-USB   /   Preview only"):"Micro-USB unplugged   /   RGB preview";
        output.Text=rx?(receiverEnabled?"Stop sending":"Use receiver"):cable?"Save color":"Save for USB";
        output.Enabled=rx || !cable || save!=SaveState.Saving;
        if(strengthDue!=0) detail.Text="HyperSense "+strength.Value+"%. Release to save. Keep USB connected.";
        else if(hapticCheck!=0) detail.Text="Saving haptics. Keep USB connected.";
        else if(now>=messageUntil) detail.Text=rx?(receiverEnabled?"Receiver mode is experimental. Check the logos.":"Close Synapse before using receiver mode."):
            cable?CableDetail():"Preview only. Connect USB with this app open to apply lighting.";
    }
    // The analog cable carries the rendered signal only. This control never
    // writes to the headset and never raises bass above the original signal.
    Label strengthLabel;
    bool auxOnly, auxLayoutReady, auxChosen;
    int auxLevel=100;
    long auxWriteAt;
    void ReadAuxLevel() {
        try {
            using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(AudioKey)){
                object raw=key==null?null:key.GetValue("AuxBass");
                if(raw is int && (int)raw>=1 && (int)raw<=100) {
                    auxLevel=(int)raw;auxChosen=true;
                }
            }
        } catch(Exception) { /* Keep the original signal on an unreadable preference. */ }
    }
    void PersistAux() {
        if(auxWriteAt==0)return;
        auxWriteAt=0;
        try {
            using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(AudioKey))
                key.SetValue("AuxBass",auxLevel);
        } catch(Exception) { AudioMessage("Could not save the AUX level on this PC."); }
    }
    void ChangeAux(int value) {
        if(!auxOnly || !IsLive || switching || channelTest!=null)return;
        auxLevel=Math.Max(1,Math.Min(100,value));
        auxChosen=true;
        auxWriteAt=clock.ElapsedMilliseconds+450;
        strength.Value=auxLevel;
        strengthValue.Text=auxLevel+"%";
        UpdateLink();
        if(!bassClock.IsRunning) {
            audioErrorUntil=clock.ElapsedMilliseconds+3500;
            audioState.ForeColor=mint;
            audioState.Text=auxLevel==100?"Original bass restored. Motor power is unchanged.":
                "AUX bass "+auxLevel+"%. Less bass can reduce vibration.";
        }
    }
    void SetAuxLayout(bool offline) {
        if(auxLayoutReady && offline==auxOnly)return;
        auxLayoutReady=true;
        auxOnly=offline;
        strength.Capture=false;
        strengthDue=0;
        if(offline && !auxChosen)auxLevel=linked && lastMotorOn?lastMotorLevel:100;
        strengthLabel.Text=offline?"AUX BASS":"INTENSITY";
        strength.AccessibleName=offline?"AUX bass for vibration":"HyperSense intensity";
        bassTip.SetToolTip(strength,offline?
            "Changes deep bass through Nari 7.1. Keep the headset powered on with haptics enabled.":
            "Connect Micro-USB and turn haptics on. Linked bass follows the hardware slider.");
        bassTip.SetToolTip(haptics,offline?
            "Reduce the bass that drives vibration. Only USB can switch the motors off.":
            "Click to switch HyperSense on or off. Micro-USB is needed to change the setting.");
        bassTip.SetToolTip(linkBass,offline?
            "Restore unmodified bass. Does not change Windows volume or headset settings.":
            "Nari 7.1 only. Low intensity reduces deep bass and the vibration it drives.");
        if(audioErrorUntil<=clock.ElapsedMilliseconds && !bassClock.IsRunning)RefreshAudio();
    }
    void ShowAuxControls() {
        bool available=!switching && channelTest==null;
        bool live=IsLive;
        haptics.Text=live?"Low rumble":"Use Nari 7.1";
        haptics.Enabled=available && (live || nari.Enabled);
        haptics.ForeColor=live && auxLevel==1?mint:Color.White;
        haptics.AccessibleDescription=live?"Set the AUX bass level to minimum":"Select Nari 7.1 to adjust AUX vibration";
        strength.Enabled=live && available;
        if(!strength.Capture)strength.Value=auxLevel;
        strengthValue.Text=live?auxLevel+"%":"7.1";
        strengthValue.ForeColor=strength.Enabled?mint:muted;
        UpdateLink();
    }
    bool WriteLightingPrefs() {
        return Preferences.Save(selected.ToArgb()&0xffffff,mode,brightness);
    }
    Button linkBass;
    bool linked=true, lastMotorOn;
    int lastMotorLevel=100;
    void ReadLink() {
        try {
            using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(AudioKey))
                if(key!=null) linked=!Object.Equals(key.GetValue("LinkAuxBass"),0);
        } catch(Exception) { linked=false; }
    }
    void ToggleLink(object sender,EventArgs e) {
        if(auxOnly) {ChangeAux(100);return;}
        linked=!linked;
        UpdateLink();
        try {
            using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(AudioKey))
                key.SetValue("LinkAuxBass",linked?1:0);
        } catch(Exception) { AudioMessage("Could not save the bass link preference.");return; }
        AudioMessage(linked?"Lower intensity also reduces deep bass in Nari 7.1.":
            "Bass unchanged. Only the headset setting follows intensity.");
        audioState.ForeColor=mint;
    }
    int LinkedLevel {
        get {
            if(auxOnly)return auxLevel;
            if(!linked || !lastMotorOn) return 100;
            return strengthDue!=0?strength.Value:lastMotorLevel;
        }
    }
    void UpdateLink() {
        bool live=IsLive;
        var current=renderer;
        if(current!=null)current.BassLevel=LinkedLevel;
        linkBass.Enabled=live && !switching && channelTest==null;
        if(auxOnly){
            linkBass.Text="Full bass";
            linkBass.ForeColor=live && auxLevel==100?mint:Color.White;
            linkBass.AccessibleDescription="Restore original AUX bass";
            return;
        }
        linkBass.Text=live && linked?"Bass linked":"Link bass";
        linkBass.ForeColor=live && linked?mint:Color.White;
        linkBass.AccessibleDescription=live && linked?
            "Intensity also controls the deep bass reaching the motors. Click for hardware only.":
            "Link intensity to deep bass in Nari 7.1.";
    }
    TrackBar strength;
    Label strengthValue;
    long strengthDue, hapticRetryAt;
    int hapticRetries;
    void UpdateHaptics(bool connected,long now) {
        if(!connected) strengthDue=0;
        if(connected && !hapticKnown && hapticCheck==0 && now>=hapticRetryAt &&
            hapticRetries<3 && save!=SaveState.Saving && save!=SaveState.Waiting) {
            hapticRetries++;
            hapticRetryAt=now+2000;
            hapticKnown=headset.ReadHaptics(out hapticOn,out hapticLevel);
        }
        if(connected && hapticKnown && hapticCheck==0) {
            hapticRetries=0;
            lastMotorLevel=hapticLevel;
            lastMotorOn=hapticOn;
        }
        if(hapticCheck!=0 && (!connected || now>=hapticCheck)) {
            if(connected && headset.HapticsReady(hapticOn,hapticLevel)) {
                hapticCheck=0;
                lastMotorLevel=hapticLevel; lastMotorOn=hapticOn;
                AudioMessage("HyperSense "+(hapticOn?"on":"off")+" at "+hapticLevel+"%. Saved to headset.");
                audioState.ForeColor=mint;
            } else if(!connected || now>=hapticDeadline) {
                hapticCheck=0; hapticKnown=false; hapticRetryAt=now+700;
                AudioMessage("Could not verify haptics. Power on the headset and retry.");
            } else hapticCheck=now+500;
        }
        if(auxOnly) {ShowAuxControls();return;}
        haptics.AccessibleDescription="HyperSense hardware switch";
        bool busy=switching || channelTest!=null || hapticCheck!=0 ||
            save==SaveState.Saving || save==SaveState.Waiting;
        if(strengthDue!=0 && !busy && !strength.Capture && now>=strengthDue) {
            strengthDue=0;
            if(connected && hapticKnown && hapticOn && strength.Value!=hapticLevel) {
                ApplyHaptics(true,strength.Value);
                busy=true;
            }
        }
        bool known=connected && hapticKnown;
        haptics.Enabled=connected && !busy && strengthDue==0;
        haptics.Text=hapticCheck!=0?"Saving...":!connected?"Haptics":!known?"Read haptics":
            hapticOn?"Haptics on":"Haptics off";
        haptics.ForeColor=known && hapticOn?mint:Color.White;
        strength.Enabled=known && hapticOn && !busy;
        if(strengthDue==0 && !strength.Capture)
            strength.Value=known?hapticLevel:Math.Max(strength.Minimum,lastMotorLevel);
        strengthValue.Text=known?strength.Value+"%":connected?"Read":"USB";
        strengthValue.ForeColor=strength.Enabled?mint:muted;
        UpdateLink();
    }
    void ApplyHaptics(bool enable,int value) {
        if(enable!=hapticOn) StopBass();
        if(!headset.SetHaptics(hapticOn,hapticLevel,enable,value)) {
            hapticKnown=false;hapticRetryAt=clock.ElapsedMilliseconds+700;
            AudioMessage("Change not confirmed. Refreshing the headset setting.");
            return;
        }
        hapticOn=enable; hapticLevel=value;
        if(enable && lastMotorOn) lastMotorLevel=value;
        hapticCheck=clock.ElapsedMilliseconds+1600;
        hapticDeadline=hapticCheck+5000;
    }
    void ToggleHaptics(object sender,EventArgs e) {
        if(auxOnly) {
            if(IsLive)ChangeAux(1);
            else SwitchOutput(Spatial.Choice.Nari);
            return;
        }
        StopBass();
        if(!hapticKnown) {
            hapticKnown=headset.ReadHaptics(out hapticOn,out hapticLevel);
            if(!hapticKnown) AudioMessage("Power on the Nari and reconnect Micro-USB.");
        } else ApplyHaptics(!hapticOn,hapticLevel);
        UpdateHaptics(true,clock.ElapsedMilliseconds);
    }
    void OutputClick(object sender,EventArgs e) {
        lightingChosen=true;
        if(!headset.Connected) {
            detail.Text=WriteLightingPrefs()?"Saved on PC. Reconnect USB with the app open to apply.":"Could not save your lighting choice on this PC.";
            messageUntil=clock.ElapsedMilliseconds+5500;
            return;
        }
        if(headset.Receiver) {
            receiverEnabled=!receiverEnabled;
            last=Color.Empty; messageUntil=0; Tick(null,EventArgs.Empty);
        } else if(headset.Connected) {
            if(!profileCapable) profileCapable=headset.IsClient0106();
            QueueSave(clock.ElapsedMilliseconds);
            saveAt=0; last=Color.Empty; Tick(null,EventArgs.Empty);
        }
    }
    void ReadPrefs() {
        int rgb,m,b;
        if(Preferences.TryLoad(out rgb,out m,out b)){
            selected=Hex(rgb);mode=m;brightness=b;lightingChosen=true;
        }
    }
    void AudioMessage(string message) {
        audioErrorUntil=clock.ElapsedMilliseconds+6500;
        audioState.ForeColor=Hex(0xffb964);
        audioState.Text=message;
    }
    void MarkRoute(Button b,bool chosen,bool available,string route="output") {
        b.Enabled=available;
        b.BackColor=chosen && available?mint:card;
        b.ForeColor=chosen && available?bg:Color.White;
        b.AccessibleDescription=(available?(chosen?"Selected Windows ":"Switch Windows "):"Unavailable Windows ")+route;
    }
    void RefreshMic() {
        try {
            var s=AudioRoute.ReadMic();
            bool laptop=s.Selected(s.Laptop), jack=s.Selected(s.Jack);
            MarkRoute(laptopMic,laptop,s.Laptop!=null,"microphone");
            MarkRoute(jackMic,jack,s.Jack!=null,"microphone");
            if(clock.ElapsedMilliseconds<micErrorUntil) return;
            micState.ForeColor=muted;
            micState.Text=s.Jack==null?"Jack Mic unavailable. Use a TRRS cable with 3 rings on each plug.":
                jack?"Windows uses Jack Mic for apps and calls.":
                laptop?"Jack Mic detected. Select it to use the headset for apps and calls.":
                "Choose a Windows microphone for apps and calls.";
        } catch(Exception) {
            MarkRoute(laptopMic,false,false,"microphone"); MarkRoute(jackMic,false,false,"microphone");
            micState.ForeColor=Hex(0xffb964);
            micState.Text="Cannot read Windows microphones. Retrying automatically.";
        }
    }
    void SwitchMic(bool useJack) {
        try {
            AudioRoute.SelectMic(useJack);
            micErrorUntil=0;
        } catch(Exception) {
            micErrorUntil=clock.ElapsedMilliseconds+6500;
            micState.ForeColor=Hex(0xffb964);
            micState.Text="Could not switch microphones. Check Windows Sound settings.";
        }
        RefreshMic();
    }
    bool switching;
    System.Threading.CancellationTokenSource channelTest;
    Button sonic, testChannels;
    Button nari, tune;
    AudioRoute.Bridge renderer;
    VirtualRoom.Settings listening=RoomPanel.Read();
    bool IsLive {get{return renderer!=null && renderer.Running;}}
    void Calibrate(object sender,EventArgs e) {
        using(var panel=new RoomPanel(listening,delegate(VirtualRoom.Settings value){
            listening=value;
            if(IsLive)renderer.Next=new VirtualRoom(value);
        })) panel.ShowDialog(this);
    }
    void StopRenderer() {
        var old=renderer;renderer=null;
        if(old!=null) old.Dispose();
    }
    void EndSession() {
        if(renderer==null) return;
        AudioRoute.ReleaseCable();
        StopRenderer();
    }
    void SetPlayback(Spatial.Choice choice) {
        if(choice!=Spatial.Choice.Nari){
            Spatial.Select(choice);
            StopRenderer();
            return;
        }
        var ports=AudioRoute.Read();
        if(ports.Cable==null)throw new InvalidOperationException("VB-CABLE missing. Check CABLE Input in Windows.");
        if(ports.Stereo==null)throw new InvalidOperationException(ports.StereoIssue);
        if(IsLive && ports.Selected(ports.Cable))return;
        var effect=Spatial.Read(ports.Stereo).Mode;
        if(effect!=Spatial.Mode.Sonic && effect!=Spatial.Mode.Off)
            throw new InvalidOperationException("Disable spatial sound on Realtek first.");
        if(Spatial.Read(ports.Cable).Mode!=Spatial.Mode.Off)
            throw new InvalidOperationException("Disable spatial sound on CABLE Input first.");
        bool sonicWasOn=effect==Spatial.Mode.Sonic;
        StopRenderer();
        var fresh=new AudioRoute.Bridge(ports,listening);
        try {
            if(sonicWasOn) Spatial.Set(ports.Stereo,Spatial.Mode.Off);
            fresh.BassLevel=auxOnly?auxLevel:(linked && lastMotorOn?lastMotorLevel:100);
            fresh.Start();
            AudioRoute.Select(false,ports.Stereo,ports.Cable);
            renderer=fresh;
        } catch {
            fresh.Dispose();
            if(sonicWasOn)Spatial.Set(ports.Stereo,Spatial.Mode.Sonic);
            if(ports.Selected(ports.Cable)) AudioRoute.ReleaseCable();
            throw;
        }
    }
    void RefreshAudio() {
        if(switching || channelTest!=null) return;
        try {
            var s=AudioRoute.Read();
            if(renderer!=null && (!IsLive || !s.Selected(s.Cable))) {
                string error=renderer.Error;
                EndSession();
                s=AudioRoute.Read();
                if(error!=null) AudioMessage(error);
            }
            bool live=IsLive && s.Selected(s.Cable);
            MarkRoute(nari,live,s.Cable!=null && s.StereoIssue==null);
            var spatial=Spatial.Read(s.Stereo);
            bool aux=s.Selected(s.Stereo), thx=s.Selected(s.Surround);
            bool on=aux && spatial.Mode==Spatial.Mode.Sonic;
            bool plain=aux && spatial.Mode==Spatial.Mode.Off;
            MarkRoute(stereo,plain,s.StereoIssue==null);
            MarkRoute(sonic,on,s.StereoIssue==null && spatial.Supported);
            MarkRoute(surround,thx,s.SurroundIssue==null);
            testChannels.Enabled=live || on || (thx && s.SurroundIssue==null);
            if(bassClock.IsRunning || clock.ElapsedMilliseconds<audioErrorUntil) return;
            string issue=s.StereoIssue;
            if(thx) issue=s.SurroundIssue;
            if(thx && spatial.Mode==Spatial.Mode.Sonic) issue="Two effects active. Select THX again to turn Sonic off.";
            if(aux && !on && !plain) issue=spatial.Mode==Spatial.Mode.Other?
                "Another spatial format is active on Realtek.":"Realtek selected. Spatial format unconfirmed.";
            audioState.ForeColor=issue==null?muted:Hex(0xffb964);
            if(!live && s.Selected(s.Cable)) issue="CABLE Input selected. Start Nari 7.1 for audio.";
            audioState.Text=issue??(live && auxOnly?"Nari 7.1 active. AUX bass affects vibration if haptics are on.":
                live?"Nari 7.1 active on AUX. Minimize to keep playing.":
                on?"Windows Sonic active on AUX. Select 7.1 in games that offer it.":
                thx?"Routed to THX. Use your own Razer ID in Open THX.":
                plain?"Realtek stereo on AUX. Spatial sound is off.":
                "Windows is using another output.");
        } catch(Exception) {
            MarkRoute(nari,false,false); MarkRoute(stereo,false,false); MarkRoute(surround,false,false); MarkRoute(sonic,false,false);
            testChannels.Enabled=false;
            audioState.ForeColor=Hex(0xffb964);
            audioState.Text="Cannot read Windows audio. Retrying automatically.";
        }
    }
    void AudioBusy(bool busy) {
        tune.Enabled=!busy;
        testHaptics.Enabled=!busy;
        if(busy) {
            nari.Enabled=stereo.Enabled=sonic.Enabled=surround.Enabled=false;
            testChannels.Enabled=channelTest!=null;
        } else RefreshAudio();
    }
    const string AudioKey=@"Software\NariUSB";
    void RestorePlayback(object sender,EventArgs e) {
        try {
            using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(AudioKey)) {
                if(key==null) return;
                if(Object.Equals(key.GetValue("RestoreNari"),1)) {
                    var p=AudioRoute.Read();
                    if(p.Cable!=null && (p.Selected(p.Stereo) || p.Selected(p.Cable)))
                        SwitchOutput(Spatial.Choice.Nari,true);
                    return;
                }
                if(!Object.Equals(key.GetValue("RestoreSonic"),1))return;
            }
            var audio=AudioRoute.Read();
            // Never pull audio back from HDMI, Bluetooth, or split defaults.
            if(!audio.Selected(audio.Stereo) && !audio.Selected(audio.Surround)) return;
            var mode=Spatial.Read(audio.Stereo);
            if(!mode.Supported || (mode.Mode!=Spatial.Mode.Off && mode.Mode!=Spatial.Mode.Sonic)) return;
            if(audio.Selected(audio.Stereo) && mode.Mode==Spatial.Mode.Sonic) return;
            SwitchOutput(Spatial.Choice.Sonic,true);
        } catch(Exception) { AudioMessage("Could not restore audio. Select an output above."); }
    }
    async void SwitchOutput(Spatial.Choice choice,bool restoring=false) {
        if(switching || channelTest!=null) return;
        if(strengthDue!=0 || hapticCheck!=0) {AudioMessage("Wait for HyperSense to save, then retry.");return;}
        StopBass();
        switching=true; AudioBusy(true);
        audioState.Text="Checking Windows playback..."; audioState.ForeColor=muted;
        try {
            await System.Threading.Tasks.Task.Run(delegate { SetPlayback(choice); });
            audioErrorUntil=0;
            if(!restoring) {
                try {
                    using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(AudioKey))
                        {
                            key.SetValue("RestoreSonic",choice==Spatial.Choice.Sonic?1:0);
                            key.SetValue("RestoreNari",choice==Spatial.Choice.Nari?1:0);
                        }
                } catch(Exception) { AudioMessage("Output changed. Could not save the startup preference."); }
            }
        } catch(InvalidOperationException ex) { AudioMessage(ex.Message); }
        catch(Exception) { AudioMessage("Cannot switch playback. Check Windows Sound settings."); }
        finally {switching=false; AudioBusy(false);}
    }
    async void TestChannels(object sender,EventArgs e) {
        if(channelTest!=null) {channelTest.Cancel();return;}
        if(switching || strengthDue!=0 || hapticCheck!=0) return;
        StopBass();
        var cancel=new System.Threading.CancellationTokenSource();
        channelTest=cancel;
        AudioBusy(true);
        testChannels.Text="Stop test";
        audioErrorUntil=0; audioState.ForeColor=mint;
        audioState.Text="Preparing eight channels...";
        try {
            var s=AudioRoute.Read();
            string id=IsLive && s.Selected(s.Cable)?s.Cable:s.Selected(s.Stereo) && Spatial.Read(s.Stereo).Mode==Spatial.Mode.Sonic?s.Stereo:
                s.Selected(s.Surround) && s.SurroundIssue==null?s.Surround:null;
            if(id==null) {AudioMessage("Select a 7.1 mode before testing.");return;}
            IProgress<int> progress=new Progress<int>(delegate(int i) {
                if(channelTest==cancel && !cancel.IsCancellationRequested)
                    audioState.Text="7.1 test    "+(i+1)+" / 8     "+AudioRoute.Locations[i];
            });
            await System.Threading.Tasks.Task.Run(delegate {
                AudioRoute.Stream71(id,progress.Report,cancel.Token);
            });
        } catch(Exception) { AudioMessage("7.1 test stopped. Check the playback device."); }
        finally {
            channelTest=null; cancel.Dispose();
            if(!IsDisposed) {testChannels.Text="Test 7.1";AudioBusy(false);}
        }
    }
    protected override void OnFormClosing(FormClosingEventArgs e) {
        if((switching || strengthDue!=0 || hapticCheck!=0) && e.CloseReason==CloseReason.UserClosing) e.Cancel=true;
        if(channelTest!=null) channelTest.Cancel();
        if(!e.Cancel && renderer!=null) {
            try {EndSession();}
            catch(Exception) {
                if(e.CloseReason==CloseReason.UserClosing) {
                    e.Cancel=true;
                    AudioMessage("Select Stereo in Windows before closing.");
                }
            }
        }
        base.OnFormClosing(e);
    }
    // A stereo audio stimulus for the headset's own bass processing.
    // No USB reports, gain changes or synthetic motor status.
    internal static byte[] BassWave() {
        const int rate=48000, frames=rate*3;
        using(var memory=new MemoryStream())
        using(var writer=new BinaryWriter(memory)) {
            writer.Write(0x46464952); writer.Write(36+frames*4); writer.Write(0x45564157);
            writer.Write(0x20746d66); writer.Write(16); writer.Write((short)1); writer.Write((short)2);
            writer.Write(rate); writer.Write(rate*4); writer.Write((short)4); writer.Write((short)16);
            writer.Write(0x61746164); writer.Write(frames*4);
            for(int i=0;i<frames;i++) {
                int side=i/rate;
                double t=(i%rate)/(double)rate;
                // Sweep 95 to 45 Hz. Fade both ends and leave a quiet gap.
                double edge=Math.Max(0,Math.Min(1,Math.Min(t,0.78-t)/0.08));
                double gain=0.5-0.5*Math.Cos(Math.PI*edge);
                short value=(short)(7400*gain*Math.Sin(2*Math.PI*(95*t-25*t*t/0.78)));
                writer.Write(side==1?(short)0:value);
                writer.Write(side==0?(short)0:value);
            }
            return memory.ToArray();
        }
    }
    void StopBass() {
        bassTimer.Stop(); bassClock.Reset();
        if(bassPlayer!=null) {
            bassPlayer.Stop(); bassPlayer.Dispose(); bassPlayer=null;
            bassStream.Dispose(); bassStream=null;
        }
        testHaptics.Text="Test haptics";
    }
    void BassTick(object sender,EventArgs e) {
        long ms=bassClock.ElapsedMilliseconds;
        if(ms>=3000) {
            StopBass();
            audioState.ForeColor=muted;
            audioState.Text="No vibration? Power on the Nari and check the AUX plugs.";
            audioErrorUntil=clock.ElapsedMilliseconds+6500;
            return;
        }
        audioState.ForeColor=mint;
        audioState.Text="Bass test   /   "+(ms<1000?"Left earcup":ms<2000?"Right earcup":"Both earcups");
    }
    void TestHaptics(object sender,EventArgs e) {
        if(bassClock.IsRunning) {StopBass(); RefreshAudio(); return;}
        try {
            var s=AudioRoute.Read();
            if(s.StereoIssue!=null || !(s.Selected(s.Stereo) || (IsLive && s.Selected(s.Cable)) ||
               (s.Selected(s.Surround) && s.SurroundIssue==null))) {
                AudioMessage("Select an AUX mode and check the cable.");
                return;
            }
            audioErrorUntil=0;
            bassStream=new MemoryStream(BassWave(),false);
            bassPlayer=new System.Media.SoundPlayer(bassStream);
            bassPlayer.Load(); bassPlayer.Play();
            testHaptics.Text="Stop test";
            bassClock.Restart(); BassTick(null,EventArgs.Empty); bassTimer.Start();
        } catch(Exception) {StopBass(); AudioMessage("Could not play the bass test. Check Windows Sound.");}
    }
    const string ThxNotice =
        "Sign in with your own Razer ID in Razer's THX Spatial Audio app. You need your own license or eligible trial.\r\n\r\n"+
        "Only enter passwords and activation codes in Razer's app. Nari USB never asks for them.";

    // A routing choice is session-only. Only Razer can check the user's entitlement.
    bool thxRouteConfirmed;
    internal void ChooseThx(Func<string,DialogResult> ask, Action launch, Action route) {
        if(!thxRouteConfirmed) {
            var answer=ask(ThxNotice+"\r\n\r\nIs THX already set up?\r\n"+
                "Yes switches playback to THX. No opens Razer's app for setup.");
            if(answer==DialogResult.No) { launch(); return; }
            if(answer!=DialogResult.Yes) return;
            thxRouteConfirmed=true;
        }
        route();
    }
    void SelectThx(object sender,EventArgs e) {
        ChooseThx(message=>MessageBox.Show(this,message,"THX Spatial Audio",
            MessageBoxButtons.YesNoCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button3),
            LaunchThx,delegate {SwitchOutput(Spatial.Choice.Thx);});
    }
    void OpenThx(object sender,EventArgs e) {
        if(MessageBox.Show(this,ThxNotice+"\r\n\r\nOpen THX Spatial Audio now?",
            "THX Spatial Audio",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)==DialogResult.OK)
            LaunchThx();
    }
    void LaunchThx() {
        string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                                @"Razer\RzAppEngine\rzappengine.exe");
        try {
            if(!File.Exists(exe)) throw new FileNotFoundException();
            Process.Start(new ProcessStartInfo(exe,"--url-params=apps=spatial-audio"){UseShellExecute=false});
        } catch(Exception) {AudioMessage("Install THX Spatial Audio or open it from Start. Use your own Razer ID.");}
    }
    Lighting() {
#if !SIMULATED_HEADSET
        ReadPrefs();
#endif
        Text="Nari USB  |  Lighting & Audio"; BackColor=bg;
        Font=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
        AutoScaleMode=AutoScaleMode.None; FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false; StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(480,651);
        Caption("NARI   /   USB",24,20,195,12,mint,true);
        Caption("Nari Ultimate",22,41,275,28,Color.White,true);
        status=Caption("",24,84,321,14,mint);
        preview = new Panel { Left=358,Top=23,Width=98,Height=56,BackColor=card };
        preview.Paint+=delegate(object s,PaintEventArgs e) {
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var pen=new Pen(preview.BackColor.GetBrightness()>.53?bg:Color.White,3)){
                e.Graphics.DrawArc(pen,33,11,32,34,180,180);
                e.Graphics.DrawRectangle(pen,33,28,6,12);
                e.Graphics.DrawRectangle(pen,59,28,6,12);
            }
        };
        Controls.Add(preview);
        previewText=Caption("",358,83,98,13,muted);
        previewText.TextAlign=ContentAlignment.TopCenter;
        Caption("EFFECT",24,113,200,12,muted,true);
        for(int i=0;i<names.Length;i++) {
            int index=i;
            modes[i]=ActionButton(names[i],24+i*110,135,102,37,delegate { SetMode(index); });
        }
        Caption("COLOR",24,187,125,12,muted,true);
        for(int i=0;i<colors.Length;i++) {
            var c=Hex(colors[i]);
            var swatch=ActionButton("",24+i*34,210,28,32,delegate { Pick(c); });
            swatch.BackColor=c; swatch.AccessibleName=Code(c);
        }
        ActionButton("Custom",366,210,90,32,delegate {
            using(var dialog=new ColorDialog { FullOpen=true,Color=selected }) {
                if(dialog.ShowDialog(this)==DialogResult.OK) Pick(dialog.Color);
            }
        });
        Caption("BRIGHTNESS",24,258,160,12,muted,true);
        level=Caption(brightness+"%",390,256,66,14,Color.White,true);
        level.TextAlign=ContentAlignment.TopRight;
        var slider=new TrackBar { Minimum=0,Maximum=100,Value=brightness,Left=13,Top=282,
            Width=454,TickStyle=TickStyle.None,BackColor=bg,AutoSize=false,Height=34,AccessibleName="Brightness" };
        slider.ValueChanged+=delegate {lightingChosen=true;messageUntil=0;brightness=slider.Value;level.Text=brightness+"%";};
        Controls.Add(slider);
        detail=Caption("",24,314,288,13,muted); detail.Height=43;
        output=ActionButton("Save color",316,314,140,38,OutputClick);
        Controls.Add(new Panel { Left=24,Top=366,Width=432,Height=1,BackColor=card });
        tune=ActionButton("Tune 7.1",24,377,76,32,Calibrate);
        tune.ForeColor=mint;
        haptics=ActionButton("Haptics",106,377,110,32,ToggleHaptics);
        bassTip.SetToolTip(haptics,"Click to switch HyperSense on or off. Micro-USB is needed to change the setting.");
        testHaptics=ActionButton("Test haptics",222,377,124,32,TestHaptics);
        testHaptics.ForeColor=mint;
        testHaptics.AccessibleDescription="Play three bass pulses over AUX. Left, right, then both.";
        bassTip.SetToolTip(testHaptics,"Power on the Nari. Hold the earcups off your ears. Plays 3 seconds of bass through the current output.");
        bassTimer.Tick+=BassTick;
        var thx=ActionButton("Open THX",352,377,104,32,OpenThx);
        bassTip.SetToolTip(thx,"Sign in with your own Razer ID in the official THX Spatial Audio app.");
        thx.BackColor=bg; thx.ForeColor=mint;
        strengthLabel=Caption("INTENSITY",24,424,87,12,muted,true);
        ReadLink(); ReadAuxLevel();
        linkBass=ActionButton("Link bass",352,415,104,32,ToggleLink);
        bassTip.SetToolTip(linkBass,"Nari 7.1 only. Low intensity reduces deep bass as well as the vibration it drives. 100% leaves the audio unchanged.");
        strengthValue=Caption("USB",290,421,54,14,muted,true);
        strengthValue.TextAlign=ContentAlignment.TopRight;
        strength=new TrackBar { Minimum=1, Maximum=100, SmallChange=1, LargeChange=5,
            Left=100,Top=419,Width=193,Height=32,AutoSize=false,Enabled=false,
            TickStyle=TickStyle.None,BackColor=bg,AccessibleName="HyperSense intensity" };
        strength.Scroll+=delegate {
            if(!strength.Enabled) return;
            if(auxOnly){ChangeAux(strength.Value);return;}
            strengthValue.Text=strength.Value+"%";
            strengthDue=clock.ElapsedMilliseconds+650;
            UpdateLink();
            haptics.Enabled=false;
        };
        bassTip.SetToolTip(strength,"Connect Micro-USB and turn haptics on. When bass is linked, the low frequencies change immediately.");
        Controls.Add(strength);
        stereo=ActionButton("Stereo",24,457,90,38,delegate {SwitchOutput(Spatial.Choice.Stereo);});
        nari=ActionButton("Nari 7.1",120,457,112,38,delegate {SwitchOutput(Spatial.Choice.Nari);});
        bassTip.SetToolTip(nari,"Independent headphone surround. Keep Nari USB open or minimized. Requires VB-CABLE at 7.1, 48 kHz.");
        sonic=ActionButton("Sonic 7.1",238,457,108,38,delegate {SwitchOutput(Spatial.Choice.Sonic);});
        surround=ActionButton("THX 7.1",352,457,104,38,SelectThx);
        bassTip.SetToolTip(sonic,"Windows Sonic over AUX. Restored when Nari USB opens. Choose Stereo or THX to stop restoring it.");
        bassTip.SetToolTip(surround,"Use Open THX to sign in with your own Razer ID and activate THX before routing audio.");
        audioState=Caption("",24,502,320,13,muted); audioState.Height=41;
        testChannels=ActionButton("Test 7.1",352,501,104,34,TestChannels);
        testChannels.ForeColor=mint;
        bassTip.SetToolTip(testChannels,"Start at a low volume. Plays all eight channels clockwise, finishing with bass.");
        Caption("MICROPHONE   /   APPS AND CALLS",24,544,432,12,muted,true);
        laptopMic=ActionButton("Laptop mic",24,568,212,38,delegate {SwitchMic(false);});
        jackMic=ActionButton("Jack Mic",244,568,212,38,delegate {SwitchMic(true);});
        micState=Caption("",24,615,432,13,muted); micState.Height=36;
        RefreshAudio(); RefreshMic();
        audioTimer.Tick+=delegate {RefreshAudio(); RefreshMic();}; audioTimer.Start();
#if !SIMULATED_HEADSET
        Shown+=RestorePlayback;
#endif
        SetMode(mode,false); timer.Tick+=Tick; timer.Start();
    }
    [STAThread]
    static int Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool first;
        using(var mutex=new System.Threading.Mutex(true,"Local\\NariUSBLighting051B",out first)) {
            if(!first) { MessageBox.Show("Nari USB is already running. Look for it on your taskbar."); return 0; }
            Application.Run(new Lighting());
        }
        return 0;
    }
    protected override void OnFormClosed(FormClosedEventArgs e) {
        StopBass(); bassTimer.Dispose(); bassTip.Dispose();
        timer.Stop(); timer.Dispose();
        audioTimer.Stop(); audioTimer.Dispose();
        if(headset.Connected && !headset.Receiver && save==SaveState.Waiting)
            headset.BeginStatic(UnpluggedColor);
        else if(lightingChosen && headset.Connected && Animated && (receiverEnabled || save==SaveState.Confirmed || save==SaveState.LiveOnly))
            headset.Send(UnpluggedColor);
        headset.Dispose();
        PersistAux();
#if !SIMULATED_HEADSET
        if(lightingChosen)WriteLightingPrefs();
#endif
        base.OnFormClosed(e);
    }
}
