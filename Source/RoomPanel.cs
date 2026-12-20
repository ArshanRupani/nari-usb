using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class RoomPanel : Form {
    const string PathKey=@"Software\NariUSB";
    readonly Color mint=Color.FromArgb(113,248,189),dim=Color.FromArgb(173,184,198);
    readonly TrackBar[] sliders=new TrackBar[7];
    readonly Label[] labels=new Label[7];
    readonly Button[] presets=new Button[7];
    readonly TrackBar[] trims=new TrackBar[8];
    readonly Label[] trimLabels=new Label[8];
    readonly Panel graph=new Panel();
    int curve=-1;
    readonly Panel map=new Panel();
    readonly Action<VirtualRoom.Settings> preview;
    readonly VirtualRoom.Settings original;
    bool editing;
    static int[] Values(VirtualRoom.Settings s) {
        var v=new int[16]{s.Front,s.Side,s.Back,s.Surround,s.Bass,s.Voice,s.Space,s.Curve,0,0,0,0,0,0,0,0};
        Array.Copy(s.Trim,0,v,8,8);return v;
    }
    public static VirtualRoom.Settings Read() {
        try {
            using(var key=Registry.CurrentUser.OpenSubKey(PathKey)) {
                string str=key==null?null:key.GetValue("RoomEQ") as string;
                if(str!=null && str.Length<=90) {
                    int[] v=Array.ConvertAll(str.Split(','),int.Parse);
                    if(v.Length==16) {
                        var gains=new int[8];Array.Copy(v,8,gains,0,8);
                        return new VirtualRoom.Settings(v[0],v[1],v[2],v[3],v[4],v[5],v[6],v[7],gains);
                    }
                }
                string prior=key==null?null:key.GetValue("Room") as string;
                if(prior!=null && prior.Length<60) {
                    int[] a=Array.ConvertAll(prior.Split(','),int.Parse);
                    if(a.Length==7) {
                        // Map original Nari presets. Leave user-defined calibrations intact.
                        for(int i=0;i<3;i++){
                            var old=Values(VirtualRoom.Profiles[i]);
                            bool same=true;
                            for(int k=0;k<7;k++)if(a[k]!=old[k])same=false;
                            if(same)return VirtualRoom.Factory(i+1);
                        }
                        return new VirtualRoom.Settings(a[0],a[1],a[2],a[3],a[4],a[5],a[6]);
                    }
                }
            }
        } catch(Exception){}
        return VirtualRoom.Factory(1);
    }
    VirtualRoom.Settings Current() {
        int[] a=new int[8];
        for(int i=0;i<8;i++)a[i]=trims[i].Value;
        return new VirtualRoom.Settings(sliders[0].Value*5,sliders[1].Value*5,sliders[2].Value*5,
            sliders[3].Value,sliders[4].Value,sliders[5].Value,sliders[6].Value,curve,a);
    }
    void Set(VirtualRoom.Settings s) {
        editing=true;curve=s.Curve;
        int[] v=Values(s);
        for(int i=0;i<7;i++)sliders[i].Value=i<3?v[i]/5:v[i];
        for(int i=0;i<8;i++)trims[i].Value=s.Trim[i];
        editing=false;Changed();
    }
    void Changed(){
        if(editing)return;
        var s=Current();var v=Values(s);
        for(int i=0;i<7;i++)labels[i].Text=i<3?v[i]+"\u00B0":i==6?v[i]+"%":v[i].ToString("+0;-0;0")+" dB";
        for(int c=0;c<8;c++)trimLabels[c].Text=s.Trim[c].ToString("+0;-0;0")+" dB";
        for(int i=0;i<7;i++){
            bool hit=i<4?curve==i:curve<0 && String.Join(",",Values(VirtualRoom.Profiles[i-4]))==String.Join(",",v);
            presets[i].BackColor=hit?mint:Color.FromArgb(35,41,50);
            presets[i].ForeColor=hit?BackColor:Color.White;
        }
        map.Invalidate();graph.Invalidate();preview(s);
    }
    void DrawGraph(object sender,PaintEventArgs e) {
        Graphics g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
        int[] db=VirtualRoom.Targets[Math.Max(0,curve)];
        float w=graph.Width/10f;
        using(var line=new Pen(Color.FromArgb(67,82,97)))
        using(var accent=new Pen(mint,2))
        using(var bright=new SolidBrush(mint))
        using(var muted=new SolidBrush(dim))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}) {
            g.DrawLine(line,w/2,73,graph.Width-w/2,73);
            for(int i=0;i<10;i++) {
                float x=w*(i+0.5f), y=73-db[i]*9;
                if(i>0)g.DrawLine(accent,x-w,73-db[i-1]*9,x,y);
                g.FillEllipse(bright,x-3.5f,y-3.5f,7,7);
                g.DrawString(db[i].ToString("+0;-0;0"),Font,bright,x,y-15,fmt);
                int hz=VirtualRoom.Frequencies[i];
                g.DrawString((hz<1000?hz.ToString():(hz/1000)+"k")+" Hz",Font,muted,x,94,fmt);
            }
        }
    }
    Label TextAt(string text,int x,int y,int w,int h,Color c) {
        Label l=new Label{Text=text,Left=x,Top=y,Width=w,Height=h,ForeColor=c,TextAlign=ContentAlignment.MiddleLeft};
        Controls.Add(l);return l;
    }
    Button ActionAt(string text,int x,int y,int w,EventHandler handler){
        Button b=new Button{Text=text,Left=x,Top=y,Width=w,Height=36,FlatStyle=FlatStyle.Flat,
            ForeColor=Color.White,BackColor=Color.FromArgb(35,41,50),Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0; b.Click+=handler; Controls.Add(b);return b;
    }
    void DrawMap(object sender,PaintEventArgs e) {
        var s=Current();var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var grid=new Pen(Color.FromArgb(54,68,81)))
        using(var bright=new SolidBrush(mint))
        using(var text=new SolidBrush(Color.White))
        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}) {
            g.DrawEllipse(grid,26,26,174,174); g.DrawEllipse(grid,61,61,104,104);
            g.DrawLine(grid,8,113,218,113); g.DrawLine(grid,113,8,113,218);
            g.FillPolygon(bright,new[]{new Point(113,96),new Point(123,124),new Point(113,119),new Point(103,124)});
            int[] a={0,-s.Front,s.Front,-s.Side,s.Side,-s.Back,s.Back};
            string[] n={"C","FL","FR","SL","SR","BL","BR"};
            for(int i=0;i<7;i++) {
                double rad=a[i]*Math.PI/180;
                int r=i>4?96:87;
                int x=113+(int)(r*Math.Sin(rad)),y=113-(int)(r*Math.Cos(rad));
                if(i>4 && s.Back>=165)x=113+(i==5?-22:22);
                if(i==0)y=11;
                if((i==1 || i==2) && s.Front<=20)y+=11;
                g.FillEllipse(bright,x-4,y-4,8,8);
                g.DrawString(n[i],Font,text,x,y+(y<113?14:-14),format);
            }
        }
    }
    public RoomPanel(VirtualRoom.Settings current,Action<VirtualRoom.Settings> apply) {
        original=current; preview=apply;
        Text="Nari USB  |  Tune 7.1";BackColor=Color.FromArgb(16,19,23);ForeColor=Color.White;
        Font=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
        ClientSize=new Size(882,616);FormBorderStyle=FormBorderStyle.FixedDialog;
        StartPosition=FormStartPosition.CenterParent;MinimizeBox=MaximizeBox=false;
        TextAt("Nari 7.1",23,12,162,39,Color.White).Font=new Font("Segoe UI",25,FontStyle.Bold,GraphicsUnit.Pixel);
        TextAt("Select a preset to load its EQ and reset speaker settings. Save to keep changes.",199,19,660,26,dim);
        TextAt("THX EQ",24,61,68,31,mint);
        string[] choices={"Default","Game","Movie","Music","Gaming","Cinema","Music"};
        for(int i=0;i<7;i++){
            int index=i;
            int x=i<4?97+i*97:550+(i-4)*104;
            presets[i]=ActionAt(choices[i],x,58,i<4?91:98,delegate {
                Set(index<4?VirtualRoom.Factory(index):VirtualRoom.Profiles[index-4]);
            });
            presets[i].AccessibleName=(i<4?"THX EQ ":"Nari ")+choices[i];
        }
        TextAt("NARI",494,61,52,31,dim);
        graph.SetBounds(24,108,834,113);
        graph.BackColor=Color.FromArgb(24,29,36); graph.Paint+=DrawGraph; Controls.Add(graph);
        TextAt("SPEAKER POSITIONS",24,235,225,24,mint);
        TextAt("ROOM && TONE",269,235,250,24,mint);
        TextAt("CHANNEL TRIM",591,235,175,24,mint);
        map.SetBounds(21,276,226,226);map.Paint+=DrawMap;Controls.Add(map);
        TextAt("Facing the center speaker",23,505,220,23,dim).TextAlign=ContentAlignment.MiddleCenter;
        string[] names={"Front angle","Side angle","Rear angle","Surround","Bass","Dialogue","Room"};
        int[] min={3,13,24,-6,-6,-6,0},max={12,23,35,6,6,6,100};
        for(int i=0;i<7;i++){
            int y=271+38*i;
            TextAt(names[i],269,y,89,25,Color.White);
            var t=new TrackBar{Minimum=min[i],Maximum=max[i],TickStyle=TickStyle.None,AutoSize=false,
                LargeChange=i==6?10:1,BackColor=BackColor,AccessibleName=names[i]};
            t.SetBounds(355,y,157,30);t.Scroll+=delegate{Changed();};Controls.Add(t);sliders[i]=t;
            labels[i]=TextAt("",511,y,56,25,mint);labels[i].TextAlign=ContentAlignment.MiddleRight;
        }
        int[] order={0,1,2,6,7,4,5,3};
        string[] channels={"Front L","Front R","Center","LFE","Rear L","Rear R","Side L","Side R"};
        for(int i=0;i<8;i++){
            int c=order[i], y=268+33*i;
            TextAt(channels[c],591,y,62,25,Color.White);
            var t=new TrackBar{Minimum=-6,Maximum=12,TickStyle=TickStyle.None,AutoSize=false,
                LargeChange=1,BackColor=BackColor,AccessibleName=channels[c]+" gain"};
            t.SetBounds(651,y,151,29);t.Scroll+=delegate{Changed();};Controls.Add(t);trims[c]=t;
            trimLabels[c]=TextAt("",803,y,55,25,mint);trimLabels[c].TextAlign=ContentAlignment.MiddleRight;
        }
        var flat=ActionAt("Zero trims",750,231,108,delegate{
            foreach(var t in trims)t.Value=0;Changed();
        });flat.Height=29;
        TextAt("Independent renderer with measured ear responses by Bill Gardner and Keith Martin\nMIT Media Laboratory, 1994. EQ chart shows target gains in dB.",24,550,595,49,dim).Font=new Font("Segoe UI",13,GraphicsUnit.Pixel);
        CancelButton=ActionAt("Cancel",633,556,102,delegate {Close();});
        var save=ActionAt("Save",746,556,112,delegate {
            try {
                using(var k=Registry.CurrentUser.CreateSubKey(PathKey))k.SetValue("RoomEQ",String.Join(",",Values(Current())));
                DialogResult=DialogResult.OK;Close();
            } catch(Exception){MessageBox.Show(this,"Could not save your listening settings.");}
        });save.BackColor=mint;save.ForeColor=BackColor;AcceptButton=save;
        FormClosed+=delegate {if(DialogResult!=DialogResult.OK)preview(original);};
        Set(current);
    }
}
