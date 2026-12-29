using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A no-activate, click-through, premultiplied-alpha caption. Redraw only
// when the words, DPI, or position of the tail inside the bitmap changes.
internal sealed class CatBubble : Form
{
    [StructLayout(LayoutKind.Sequential)]
    struct DIB {
        public int size,width,height;
        public short planes,bits;
        public int format,length,x,y,palette,important;
    }
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    struct Alpha { public byte operation,flags,opacity,perPixel; }
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref DIB info,uint mode,out IntPtr bits,IntPtr file,uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dst,ref Point pos,ref Size size,IntPtr dc,ref Point src,uint key,ref Alpha alpha,uint mode);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr z,int x,int y,int cx,int cy,uint flags);
    string words="";
    float scale;
    int tip,available;
    bool below;
    Size extent;
    Point last;
    Font caption;
    readonly StringFormat format = new StringFormat {
        Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
        Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.LineLimit
    };

    public CatBubble(){
        FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;
        TopMost=true;
        Bounds=new Rectangle(-19000,-19000,1,1);
    }
    protected override CreateParams CreateParams{
        get {
            var p=base.CreateParams;
            p.ExStyle|=0x80000|0x20|0x80|0x08000000;
            return p;
        }
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override void WndProc(ref Message m){
        if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }
    protected override void Dispose(bool disposing){
        if(disposing){if(caption!=null)caption.Dispose();format.Dispose();}
        base.Dispose(disposing);
    }
    int D(float n){return (int)Math.Round(scale*n);}
    public void Say(string text,Point anchor,Rectangle workArea,float dpi){
        if(IsDisposed)return;
        words=(text??"").Trim();
        if(words.Length==0){Hide();return;}
        Place(anchor,workArea,dpi,true);
    }
    public void Follow(Point anchor,Rectangle workArea,float dpi){
        if(Visible && !IsDisposed && words.Length!=0)Place(anchor,workArea,dpi,false);
    }
    void Place(Point anchor,Rectangle work,float dpi,bool fresh){
        float next=Math.Max(.75f,dpi>8?dpi/96f:dpi);
        if(work.Width<96 || work.Height<80){Hide();return;}
        if(fresh || scale!=next || available!=work.Width){
            fresh=true;scale=next;available=work.Width;
            if(caption!=null)caption.Dispose();
            caption=new Font("Microsoft YaHei UI",14.5f*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            int width=Math.Max(1,Math.Min(work.Width-D(56),D(252)));
            using(var b=new Bitmap(1,1))
            using(var g=Graphics.FromImage(b)){
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                var measured=g.MeasureString(words,caption,width,format);
                int w=Math.Max(D(29),Math.Min(width,(int)Math.Ceiling(measured.Width)+D(3)));
                int h=Math.Min((int)Math.Ceiling(caption.GetHeight(g)*4+2),(int)Math.Ceiling(measured.Height)+D(1));
                extent=new Size(Math.Min(available,w+D(44)),h+D(38));
            }
        }
        bool lower=anchor.Y-extent.Height-D(3)<work.Top;
        int left=anchor.X-extent.Width/2, top=anchor.Y-extent.Height-D(1);
        if(lower){
            // Prefer the outer side of an ear to covering the face.
            left=anchor.X<work.Left+work.Width/2?anchor.X+D(31):anchor.X-D(31)-extent.Width;
            top=anchor.Y+D(3);
        }
        left=Math.Max(work.Left,Math.Min(left,work.Right-extent.Width));
        top=Math.Max(work.Top,Math.Min(top,work.Bottom-extent.Height));
        int tail=Math.Max(D(26),Math.Min(extent.Width-D(26),anchor.X-left));
        var pos=new Point(left,top);
        if(fresh || tail!=tip || below!=lower){
            tip=tail;below=lower;
            if(!PaintLayer(pos)){Hide();return;}
            if(!Visible)Show();
        } else if(last!=pos) {
            SetWindowPos(Handle,IntPtr.Zero,left,top,0,0,0x15);
        }
        last=pos;
    }
    // Build one outline, including the pointer, to avoid seams on a dark desktop.
    GraphicsPath Outline(float dy){
        float l=D(7),r=extent.Width-D(7),t=D(6)+(below?D(9):0)+dy;
        float b=extent.Height-D(8)-(below?0:D(9))+dy;
        float d=Math.Min(D(30),b-t);
        var path=new GraphicsPath();
        path.AddArc(l,t,d,d,180,90);
        if(below){
            path.AddLine(tip-D(7),t,tip,t-D(8));
            path.AddLine(tip,t-D(8),tip+D(7),t);
        }
        path.AddArc(r-d,t,d,d,270,90);
        path.AddArc(r-d,b-d,d,d,0,90);
        if(!below){
            path.AddLine(tip+D(7),b,tip,b+D(8));
            path.AddLine(tip,b+D(8),tip-D(7),b);
        }
        path.AddArc(l,b-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }
    void DrawCaption(Graphics g){
        g.Clear(Color.Transparent);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        for(int i=4;i>=1;i--){
            using(var path=Outline(D(1.7f)))
            using(var soft=new Pen(Color.FromArgb(8,70,48,38),2*i*scale)){
                soft.LineJoin=LineJoin.Round;
                g.DrawPath(soft,path);
            }
        }
        using(var path=Outline(0))
        using(var fill=new SolidBrush(Color.FromArgb(255,253,246)))
        using(var edge=new Pen(Color.FromArgb(204,182,161),scale))
        using(var ink=new SolidBrush(Color.FromArgb(60,46,43))){
            edge.LineJoin=LineJoin.Round;
            g.FillPath(fill,path);g.DrawPath(edge,path);
            var box=new RectangleF(D(19),D(6)+(below?D(9):0),extent.Width-D(38),extent.Height-D(23));
            g.DrawString(words,caption,ink,box,format);
        }
    }
    bool PaintLayer(Point pos){
        IntPtr dc=CreateCompatibleDC(IntPtr.Zero),bits,bmp=IntPtr.Zero,old=IntPtr.Zero;
        if(dc==IntPtr.Zero)return false;
        try{
            var desc=new DIB{size=40,width=extent.Width,height=-extent.Height,planes=1,bits=32};
            bmp=CreateDIBSection(dc,ref desc,0,out bits,IntPtr.Zero,0);
            if(bmp==IntPtr.Zero || bits==IntPtr.Zero)return false;
            old=SelectObject(dc,bmp);
            using(var bitmap=new Bitmap(extent.Width,extent.Height,extent.Width*4,PixelFormat.Format32bppPArgb,bits))
            using(var g=Graphics.FromImage(bitmap))DrawCaption(g);
            var src=Point.Empty;
            var alpha=new Alpha{opacity=255,perPixel=1};
            return UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref extent,dc,ref src,0,ref alpha,2);
        }finally{
            if(old!=IntPtr.Zero)SelectObject(dc,old);
            if(bmp!=IntPtr.Zero)DeleteObject(bmp);
            DeleteDC(dc);
        }
    }
}

// The normal (focusable) chat form is separate from the passive caption.
// The caller owns the conversation and asynchronous request lifecycle.
internal sealed partial class CatChatWindow : Form
{
    public event Action<string> SendLine;
    public event Action ClearChat;
    static readonly Color Paper=Color.FromArgb(250,247,241), Ink=Color.FromArgb(61,49,48);
    static readonly Color Muted=Color.FromArgb(112,99,94), Edge=Color.FromArgb(229,220,208);
    static readonly Color Teal=Color.FromArgb(48,105,103);
    const string Notice="计划在本机处理。普通聊天和最近五轮问答会发给 Codex。";
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point pt,int flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr h,int mode,out uint x,out uint y);
    static int Px(float value,float scale){return (int)Math.Round(value*scale);}
    int D(float n){return Px(n,factor);}
    static Font Face(float size,bool heavy){
        return new Font("Microsoft YaHei UI",size,heavy?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    }
    static GraphicsPath Round(RectangleF r,float radius){
        float d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
        var a=new GraphicsPath();
        a.AddArc(r.X,r.Y,d,d,180,90);
        a.AddArc(r.Right-d,r.Y,d,d,270,90);
        a.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
        a.AddArc(r.X,r.Bottom-d,d,d,90,90);
        a.CloseFigure();
        return a;
    }
    static void Box(Graphics g,RectangleF r,float radius,Color fill,Color border,float w){
        using(var path=Round(r,radius))
        using(var b=new SolidBrush(fill)){
            g.FillPath(b,path);
            if(w>0)using(var pen=new Pen(border,w))g.DrawPath(pen,path);
        }
    }
    static void LabelAt(Graphics g,string value,Font font,Color color,Rectangle r,bool center){
        TextRenderer.DrawText(g,value,font,r,color,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|
            TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|
            (center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
    }

    // A seal-point kitten drawn in 48 local units at the display's native DPI.
    static void Kitten(Graphics g,float x,float y,float size){
        var state=g.Save();
        g.TranslateTransform(x,y);g.ScaleTransform(size/48,size/48);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var bg=new SolidBrush(Color.FromArgb(214,231,225)))
        using(var seal=new SolidBrush(Color.FromArgb(69,46,46)))
        using(var pink=new SolidBrush(Color.FromArgb(202,147,133)))
        using(var eye=new SolidBrush(Color.FromArgb(142,216,246)))
        using(var dark=new SolidBrush(Color.FromArgb(44,32,37)))
        using(var smile=new Pen(Color.FromArgb(238,196,174),1.24f)){
            g.FillEllipse(bg,0,0,48,48);
            g.TranslateTransform(24,25);g.RotateTransform(-7);
            for(int i=0;i<2;i++){
                var side=g.Save();
                if(i==1)g.ScaleTransform(-1,1);
                using(var ear=new GraphicsPath()){
                    ear.AddBezier(-16,-2,-16,-8,-15,-20,-13,-20);
                    ear.AddBezier(-13,-20,-11,-20,-5,-13,-4,-8);
                    ear.CloseFigure();g.FillPath(seal,ear);
                }
                g.FillPolygon(pink,new PointF[]{new PointF(-13,-15),new PointF(-14,-6),new PointF(-8,-9)});
                g.Restore(side);
            }
            using(var head=new GraphicsPath()){
                head.AddEllipse(-17,-13,34,29);
                using(var mask=new PathGradientBrush(head)){
                    mask.CenterPoint=new PointF(0,3);
                    mask.CenterColor=Color.FromArgb(63,42,42);
                    mask.SurroundColors=new[]{Color.FromArgb(247,217,176)};
                    mask.FocusScales=new PointF(.53f,.48f);
                    g.FillPath(mask,head);
                }
            }
            for(int i=-1;i<=1;i+=2){
                g.FillEllipse(eye,i*6-3.5f,-3,7,7.8f);
                g.FillEllipse(dark,i*6-2.15f,-2.45f,4.3f,5.8f);
                g.FillEllipse(Brushes.White,i*6-1.6f,-1.84f,1.65f,1.65f);
                g.DrawBezier(smile,0,6,i*.8f,7.8f,i*2.5f,8,i*3,6.6f);
            }
            g.FillEllipse(pink,-1.54f,4,3.08f,2.23f);
        }
        g.Restore(state);
    }
    sealed class ActionButton : Button {
        readonly int kind;
        bool hover;
        public float unit=1;
        public ActionButton(int n,string label){
            kind=n;Text=label;AccessibleName=label;Cursor=Cursors.Hand;
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        }
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(kind==1?Color.White:Paper);
            bool hot=Enabled&&(hover||(Focused&&ShowFocusCues));
            var r=new RectangleF(.5f,.5f,Width-1,Height-1);
            if(kind==1)Box(g,r,unit*11,!Enabled?Color.FromArgb(217,227,221):hot?Color.FromArgb(31,83,83):Teal,Edge,0);
            else if(kind==3)Box(g,r,unit*12,hot?Color.FromArgb(192,224,214):Color.FromArgb(218,235,228),Edge,0);
            else if(hot)Box(g,r,unit*9,Color.FromArgb(237,231,221),Edge,0);
            if(kind!=2)LabelAt(g,Text,Font,kind==1&&Enabled?Color.White:kind==3?Teal:Muted,ClientRectangle,true);
            else using(var p=new Pen(Muted,1.65f*unit)){
                p.StartCap=p.EndCap=LineCap.Round;
                float x=Width*.5f,y=Height*.5f,d=unit*5;
                g.DrawLine(p,x-d,y-d,x+d,y+d);g.DrawLine(p,x-d,y+d,x+d,y-d);
            }
        }
    }
    sealed class Composer : TextBox {
        public bool Composing;
        protected override void WndProc(ref Message m){
            if(m.Msg==0x10d)Composing=true;
            if(m.Msg==0x10e||m.Msg==8)Composing=false;
            base.WndProc(ref m);
        }
    }
    sealed class History : ScrollableControl {
        sealed class Line {
            public string role,text;
            public Rectangle bubble;
        }
        readonly List<Line> lines=new List<Line>();
        const TextFormatFlags Flags=TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|
            TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
        public bool waiting;
        public int tick;
        float factor=1;
        Font small;
        int D(float n){return Px(n,factor);}
        public History(){
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
            BackColor=Paper;AutoScroll=true;TabStop=false;
            AccessibleName="聊天记录";
        }
        public void SetFonts(float v,Font body,Font hint){factor=v;Font=body;small=hint;LayoutLines();}
        public void Add(string role,string text){
            lines.Add(new Line {role=role,text=text});
            LayoutLines();
        }
        public void ScrollEnd(){
            // ScrollableControl ignores AutoScrollPosition before its parent
            // has been shown. Update the display rectangle for hidden replies.
            SetDisplayRectLocation(0,-Math.Max(0,AutoScrollMinSize.Height-ClientSize.Height));
            AutoScrollPosition=new Point(0,AutoScrollMinSize.Height);
            Invalidate();
        }
        public void ResetLines(){
            lines.Clear();LayoutLines();
        }
        public void LayoutLines(){
            if(small==null||Width<50)return;
            int right=Width-D(10)-SystemInformation.VerticalScrollBarWidth;
            int width=Math.Max(1,right-D(52));
            int y=D(12);
            foreach(var line in lines){
                bool info=line.role=="info", user=line.role=="user";
                int pad=info?0:D(12), maxWidth=Math.Max(1,width-pad*2);
                var dims=TextRenderer.MeasureText(line.text,info?small:Font,new Size(maxWidth,int.MaxValue),Flags);
                int w=Math.Min(maxWidth,dims.Width)+2*pad;
                int x=info?(Width-w)/2:user?right-w:D(16);
                line.bubble=new Rectangle(x,y,w,dims.Height+(info?D(7):D(19)));
                y+=line.bubble.Height+D(11);
            }
            if(waiting)y+=D(46);
            AutoScrollMinSize=new Size(0,y+D(5));
            ScrollEnd();
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            if(small==null)return;
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            int offset=AutoScrollPosition.Y;
            if(lines.Count==0&&!waiting){
                int mid=ClientSize.Height/2;
                if(mid>D(53))Kitten(g,(ClientSize.Width-D(54))/2,mid-D(44),D(54));
                LabelAt(g,"今天归我盯了。先干哪件事？",Font,Ink,
                    new Rectangle(0,mid+(mid>D(53)?D(18):-D(11)),ClientSize.Width,D(24)),true);
                if(mid>D(77))LabelAt(g,"试着说「今天下午三点提醒我交报告」",small,Muted,
                    new Rectangle(0,mid+D(46),ClientSize.Width,D(21)),true);
            }
            foreach(var line in lines){
                var rect=line.bubble;
                rect.Offset(0,offset);
                if(rect.Bottom<0)continue;
                if(rect.Y>=ClientSize.Height)break;
                bool user=line.role=="user",info=line.role=="info";
                if(!info){
                    Box(g,rect,D(14),user?Color.FromArgb(215,236,228):Color.White,Edge,user?0:factor);
                    rect.Inflate(-D(12),0);
                }
                TextRenderer.DrawText(g,line.text,info?small:Font,rect,info?Muted:Ink,
                    Flags|TextFormatFlags.VerticalCenter|(info?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
            }
            if(waiting){
                int x=D(16),y=AutoScrollMinSize.Height-D(51)+offset;
                Box(g,new Rectangle(x,y,D(65),D(34)),D(14),Color.White,Edge,factor);
                using(var b=new SolidBrush(Teal)){
                    for(int j=0;j<3;j++){
                        float dy=(float)Math.Sin(tick*.46-j*.93)*D(2.5f);
                        g.FillEllipse(b,x+D(18+j*12),y+D(14)+dy,D(5),D(5));
                    }
                }
            }
        }
    }

    readonly History feed=new History();
    readonly Composer entry=new Composer();
    readonly ActionButton send=new ActionButton(1,"发送"),clear=new ActionButton(0,"清空"),close=new ActionButton(2,"关闭");
    readonly Timer pulse=new Timer{Interval=75};
    Font body,small,title,button;
    // Controls compare fonts by value and may keep an older instance after
    // an equivalent assignment. All pages borrow these sets until disposal.
    readonly Dictionary<float,Font[]> fontsByScale=new Dictionary<float,Font[]>();
    float factor=1;
    Rectangle field,notice;
    bool busy;
    public CatChatWindow(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
        DoubleBuffered=true;BackColor=Paper;Text="喵标 Meowse · 和猫咪聊天";
        entry.Multiline=true;entry.AcceptsReturn=true;entry.BorderStyle=BorderStyle.None;
        entry.ForeColor=Ink;entry.BackColor=Color.White;entry.MaxLength=1600;
        entry.AccessibleName="输入消息，按 Enter 发送，Shift 加 Enter 换行";
        entry.TextChanged+=delegate{CanSend();};
        entry.GotFocus+=delegate{Invalidate(field);};
        entry.LostFocus+=delegate{Invalidate(field);};
        send.Click+=delegate{Submit();};
        clear.Click+=delegate{if(ClearChat!=null)ClearChat();entry.Focus();};
        close.Click+=delegate{Hide();};
        pulse.Tick+=delegate{feed.tick++;feed.Invalidate();};
        Controls.AddRange(new Control[]{entry,send,clear,close,feed});
        entry.TabIndex=0;send.TabIndex=1;clear.TabIndex=2;close.TabIndex=3;
        SetupAgenda();
        Arrange(1,Screen.PrimaryScreen.WorkingArea);
        CanSend();
    }
    void CanSend(){
        send.Enabled=(!busy||planning)&&!String.IsNullOrWhiteSpace(entry.Text);
    }
    void Submit(){
        if(!send.Enabled || entry.Composing)return;
        var value=entry.Text.Trim();
        if(planning){
            if(WriteTask!=null && WriteTask(value))entry.Clear();
            entry.Focus();return;
        }
        if(SendLine==null)return;
        entry.Clear();entry.Focus();
        SendLine(value);
    }
    protected override void Dispose(bool disposing){
        base.Dispose(disposing);
        if(disposing){
            pulse.Dispose();
            foreach(var set in fontsByScale.Values)foreach(var font in set)font.Dispose();
            fontsByScale.Clear();
        }
    }
    protected override void OnVisibleChanged(EventArgs e){
        base.OnVisibleChanged(e);
        pulse.Enabled=Visible&&busy;
        if(Visible)feed.ScrollEnd();
    }
    void Arrange(float dpi,Rectangle area){
        // Pixel fonts avoid double-scaling when a window moves between monitors.
        factor=Math.Max(.6f,Math.Min(dpi,Math.Min((area.Width-12)/382f,(area.Height-12)/418f)));
        SuspendLayout();
        ClientSize=new Size(Math.Min(D(430),area.Width-10),Math.Min(D(576),area.Height-10));
        var oldRegion=Region;
        using(var border=Round(new RectangleF(0,0,Width,Height),D(18)))Region=new Region(border);
        if(oldRegion!=null)oldRegion.Dispose();
        Font[] fonts;
        if(!fontsByScale.TryGetValue(factor,out fonts)){
            fonts=new[]{Face(17*factor,true),Face(14.2f*factor,false),
                        Face(11.7f*factor,false),Face(13.4f*factor,false)};
            fontsByScale.Add(factor,fonts);
        }
        title=fonts[0];body=fonts[1];small=fonts[2];button=fonts[3];
        close.unit=send.unit=clear.unit=factor;
        send.Font=clear.Font=button;entry.Font=body;
        clear.SetBounds(Width-D(100),D(18),D(52),D(32));
        close.SetBounds(Width-D(44),D(18),D(32),D(32));
        int noticeH=TextRenderer.MeasureText(Notice,small,new Size(Width-D(42),int.MaxValue),
            TextFormatFlags.NoPadding|TextFormatFlags.WordBreak).Height+D(6);
        notice=new Rectangle(D(16),Height-D(10)-noticeH,Width-D(32),noticeH);
        field=new Rectangle(D(14),notice.Y-D(78),Width-D(28),D(69));
        entry.SetBounds(field.X+D(13),field.Y+D(12),field.Width-D(96),D(45));
        send.SetBounds(field.Right-D(70),field.Y+D(17),D(59),D(35));
        feed.SetBounds(D(1),D(69),Width-D(2),field.Y-D(75));
        feed.SetFonts(factor,body,small);
        ArrangeAgenda();
        ResumeLayout(false);
        Invalidate(true);
    }
    public void OpenNear(Point screenPoint){
        if(IsDisposed)return;
        if(!Visible){
            var area=Screen.FromPoint(screenPoint).WorkingArea;
            uint x,y;
            float scale=GetDpiForMonitor(MonitorFromPoint(screenPoint,2),0,out x,out y)==0?x/96f:1;
            Arrange(scale,area);
            int left=screenPoint.X+D(26);
            if(left+Width>area.Right)left=screenPoint.X-Width-D(26);
            Location=new Point(Math.Max(area.Left,Math.Min(area.Right-Width,left)),
                Math.Max(area.Top,Math.Min(area.Bottom-Height,screenPoint.Y-Height/2)));
            Show();
        }
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        Activate();entry.Focus();feed.ScrollEnd();
    }
    public void AddLine(string role,string text){
        if(!IsDisposed&&!String.IsNullOrWhiteSpace(text))feed.Add(role,text.Trim());
    }
    public void ClearLines(){
        if(!IsDisposed)feed.ResetLines();
    }
    public void SetBusy(bool on){
        if(IsDisposed)return;
        busy=on;CanSend();
        feed.waiting=on;feed.tick=0;feed.LayoutLines();
        pulse.Enabled=on&&Visible;
        Invalidate();
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}
        base.OnFormClosing(e);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(!entry.Composing){
            if(key==Keys.Escape){Hide();return true;}
            if(key==Keys.Enter&&entry.Focused){Submit();return true;}
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x2e0 && IsHandleCreated && body!=null){
            var r=(WinRect)Marshal.PtrToStructure(m.LParam,typeof(WinRect));
            var area=Screen.FromPoint(new Point(r.left,r.top)).WorkingArea;
            Arrange((m.WParam.ToInt64()&65535)/96f,area);
            Location=new Point(Math.Max(area.Left,Math.Min(area.Right-Width,r.left)),
                Math.Max(area.Top,Math.Min(area.Bottom-Height,r.top)));
            return;
        }
        base.WndProc(ref m);
        if(m.Msg==0x84 && m.Result==new IntPtr(1)){
            var point=PointToClient(new Point(unchecked((int)m.LParam.ToInt64())));
            if(point.Y<D(68)&&point.X<agendaToggle.Left)m.Result=new IntPtr(2);
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct WinRect {public int left,top,right,bottom;}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(body==null)return;
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        Box(g,new RectangleF(.5f,.5f,Width-1,Height-1),D(18),Paper,Color.FromArgb(209,197,183),factor);
        Kitten(g,D(16),D(11),D(46));
        LabelAt(g,planning?"今日计划":"和猫咪聊天",title,Ink,new Rectangle(D(73),D(10),agendaToggle.Left-D(77),D(27)),false);
        LabelAt(g,planning?ProgressText():busy?"正在想怎么回你喵…":"按回车发送",small,Muted,
            new Rectangle(D(74),D(36),agendaToggle.Left-D(78),D(21)),false);
        using(var pen=new Pen(Edge,factor))g.DrawLine(pen,D(16),D(68),Width-D(16),D(68));
        Box(g,field,D(15),Color.White,entry.Focused?Color.FromArgb(113,154,144):Edge,factor);
        if(planning)PaintAgenda(g);
        TextRenderer.DrawText(g,planning?PlanNotice:Notice,small,notice,Muted,TextFormatFlags.NoPadding|TextFormatFlags.WordBreak|
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
    }
}
