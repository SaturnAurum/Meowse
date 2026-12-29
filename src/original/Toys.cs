using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The system draws the toy itself at hardware cursor speed. Only OCR_NORMAL
// is changed, with no registry writes. Pause and exit relinquish the arrow.
partial class DesktopCat
{
    static readonly string[] toys = { "原来的箭头", "激光红点 · 拍爪", "毛线球 · 踩奶", "羽毛逗猫棒 · 连挠", "蓝蝴蝶 · 合爪", "小鱼干 · 偷吃" };
    static readonly string[] tricks = { "loaf", "wiggle", "pounce", "knead", "swipe", "clap", "snack", "wash" };
    static readonly string[] trickNames = { "揣爪爪趴着", "扭屁股蓄力", "扑向红点", "交替踩奶", "连挠羽毛", "站起扑蝶", "闻闻小鱼干", "舔爪洗脸" };
    int toy, restMode, animal, dogStyle;
    static readonly string[] species = {"猫咪","哈士奇"};
    static readonly string[] dogStyles = {"A · 银灰经典","C · 浅灰毛绒"};
    static readonly string[] dogActions = {
        "idle","walk","trot","run","paw","dig","bow","howl","tilt","shake","sniff",
        "sit","pant","lie","sleep","stretch","jump","wag","lick","play","fetch","tug","give","yawn","spin"
    };
    static readonly string[] dogLabels = {
        "竖耳张望","四拍慢走","对角小跑","腾空奔跑","搭爪拍点","两爪刨坑","趴低邀玩","仰头长嚎",
        "歪头听你说话","从头甩到尾","贴地嗅闻","乖乖坐好","吐舌喘气","伸爪趴下","蜷身盖鼻",
        "前后伸懒腰","跳起扑接","摇尾迎接","舔舔鼻尖","邀玩小跳","低头叼球","咬绳拔河",
        "坐下握手","趴着打哈欠","转圈撒欢"
    };
    static readonly string[] dogToys = {"原来的箭头","激光红点 · 搭爪","毛线球 · 叼球","羽毛逗猫棒 · 拔河","蓝蝴蝶 · 扑接","小鱼干 · 舔鼻"};
    static readonly double[] dogSeconds = new double[dogActions.Length];
    const int DogFrames = 45;
    ToolStripMenuItem animalMenu, dogMenu, dogStyleMenu;
    void AnimalMenu(){
        animalMenu=Options("切换动物",species,delegate(int id){
            animal=id;ready=false;previewPaw=0;demo="";wheel=0;effects.Stop();
            ShowAnimalOptions();SaveToys();
        });
        dogStyleMenu=Options("哈士奇的造型",dogStyles,delegate(int id){
            if(dogStyle==id)return;
            dogStyle=id;ready=false;demo="";wheel=laserClicks=0;
            Check(dogStyleMenu,dogStyle);SaveToys();
        });
        dogMenu=new ToolStripMenuItem("哈士奇的动作");
        string[] groups={"步态与探索","撒娇与玩耍","休息与伸展"};
        int[][] clips={new[]{0,1,2,3,10,5,9,24}, new[]{4,22,6,7,8,16,17,18,19,20,21},new[]{11,12,13,23,14,15}};
        for(int g=0;g<groups.Length;g++){
            var group=new ToolStripMenuItem(groups[g]);
            foreach(int key in clips[g]){
                int k=key;
                var item=new ToolStripMenuItem(dogLabels[k]);
                item.Click+=delegate{demo=dogActions[k];previewPaw=0;};
                if(k==4)item.ShortcutKeyDisplayString="左键";
                if(k==6)item.ShortcutKeyDisplayString="右键";
                if(k==7)item.ShortcutKeyDisplayString="中键";
                if(k==5)item.ShortcutKeyDisplayString="向上滚动";
                if(k==9)item.ShortcutKeyDisplayString="向下滚动";
                group.DropDownItems.Add(item);
            }
            dogMenu.DropDownItems.Add(group);
        }
        menu.Items.Add(dogMenu);
    }
    void ShowAnimalOptions(){
        SyncTalk();
        Check(animalMenu,animal);
        Check(dogStyleMenu,dogStyle);
        bool cat=animal==0;
        coatMenu.Available=restMenu.Available=showcase.Available=yarnMenu.Available=cat;
        soundMenu.Available=tricksMenu.Available=cat;
        dogMenu.Available=dogStyleMenu.Available=!cat;
        for(int i=1;i<toys.Length;i++)
            toyMenu.DropDownItems[i].Text=cat?toys[i]:dogToys[i];
    }

    ToolStripMenuItem toyMenu, restMenu, tricksMenu;
    bool toyActive;
    const int NormalCursor = 32512;
    double nextPointerCheck;
    int retryDelay;
    PointerStamp? installedPointer;
    [DllImport("user32.dll", EntryPoint="LoadCursorW")]
    static extern IntPtr LoadSystemCursor(IntPtr instance, IntPtr resource);
    [DllImport("gdi32.dll")]
    static extern uint GetPixel(IntPtr context, int x, int y);
    readonly string toyFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PawCursor", "toys.txt");
    [StructLayout(LayoutKind.Sequential)]
    struct CursorBits { public int icon, x, y; public IntPtr mask, color; }
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out CursorBits info);
    [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref CursorBits info);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr h, uint id);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint cmd, uint arg, IntPtr data, uint flags);
    static readonly Point[] tips = { Point.Empty, new Point(16,16), new Point(13,13), new Point(6,7), new Point(15,14), new Point(5,10) };

    static Color C(int n) { return Color.FromArgb(255,n>>16,(n>>8)&255,n&255); }
    static void Dot(Graphics g, Color c, float x, float y, float r) {
        using(var b=new SolidBrush(c)) g.FillEllipse(b,x-r,y-r,r*2,r*2);
    }
    static void Line(Graphics g, Color c, float w, params float[] v) {
        using(var p=new Pen(c,w)) {
            p.StartCap=p.EndCap=LineCap.Round; p.LineJoin=LineJoin.Round;
            if(v.Length==4) g.DrawLine(p,v[0],v[1],v[2],v[3]);
            else g.DrawBezier(p,v[0],v[1],v[2],v[3],v[4],v[5],v[6],v[7]);
        }
    }
    static void Shape(Graphics g,int fill,int edge,float width,params float[] v) {
        using(var path=new GraphicsPath()) {
            for(int i=2;i<v.Length;i+=6) path.AddBezier(v[i-2],v[i-1],v[i],v[i+1],v[i+2],v[i+3],v[i+4],v[i+5]);
            path.CloseFigure();
            using(var b=new SolidBrush(C(fill)))g.FillPath(b,path);
            using(var p=new Pen(C(edge),width)){p.LineJoin=LineJoin.Round;g.DrawPath(p,path);}
        }
    }
    static Bitmap ToyImage(int id,int side) {
        using(var large=new Bitmap(side*4,side*4,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(large)){
            g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.ScaleTransform(side/8f,side/8f);
            Color dark=C(0x272037),white=C(0xfffcf4);
            switch(id){
              case 1: // A laser dot with a bright centre at the exact click point.
                for(int r=12;r>=5;r--)
                    Dot(g,Color.FromArgb(4+(12-r)*(12-r),255,0,0),16,16,r);
                Dot(g,C(0xae0000),16,16,4.3f);
                Dot(g,Color.Red,16,16,3.75f);
                Dot(g,C(0xff6860),16,16,2.1f);
                Dot(g,C(0xfff9ef),16,16,1.15f);
                break;
              case 2:
                Line(g,white,4.6f,11,21,13,34,24,18,29,28);
                Line(g,C(0xaa275a),2.4f,11,21,13,34,24,18,29,28);
                Dot(g,white,13,13,12.5f);Dot(g,C(0x761541),13,13,11.6f);
                Dot(g,C(0xe23971),13,13,10.3f);Dot(g,C(0xff7191),12,11,8.9f);
                Line(g,C(0xbb2254),1.35f,4,9,9,7,17,12,21,18);
                Line(g,C(0xffc7ce),1.45f,5,6,11,5,18,9,22,15);
                Line(g,C(0xffc7ce),1.3f,10,3,15,3,19,6,22,10);
                Line(g,C(0x9e2059),1.3f,4,18,6,13,9,11,13,11);
                Line(g,C(0xffc3d5),1.45f,7,20,8,16,12,13,16,13);
                Line(g,C(0x9e2059),1.3f,11,22,12,19,14,17,18,16);
                Dot(g,dark,13,13,1.85f);Dot(g,Color.White,13,13,1.05f);
                break;
              case 3:
                Line(g,white,4,10,10,22,2,26,7,20,15);
                Line(g,dark,1.8f,10,10,22,2,26,7,20,15);
                Line(g,white,6.6f,20,15,29,28);
                Line(g,dark,4.6f,20,15,29,28);
                Line(g,C(0xffb14f),2.35f,20,15,29,28);
                Line(g,C(0xe05e51),2.7f,26,24,29,28);
                Shape(g,0xff736b,0x65294a,1.25f,12,10,16,12,16,18,10,23,7,19,6,13,12,10);
                Shape(g,0x42d6cc,0x193954,1.4f,13,11,6,13,2,10,1,2,8,1,14,4,13,11);
                Line(g,C(0xe3ffff),1.2f,12,10,4,5);
                Dot(g,dark,13,10,3.5f); Dot(g,C(0xffcc47),13,10,2.3f);
                Dot(g,white,12,9,.95f);Dot(g,dark,6,7,1.2f);
                break;
              case 4:
                for(int i=0;i<2;i++){
                    var state=g.Save();g.TranslateTransform(15,14);if(i==1)g.ScaleTransform(-1,1);
                    Line(g,dark,1.35f,0,-3,0,-6,2,-9,4,-10);
                    Dot(g,C(0x633bc4),4,-10,1.3f);
                    Shape(g,0xad88ff,0x32256d,1.5f,0,2,7,-3,15,3,10,10,6,16,1,10,0,2);
                    Shape(g,0x55caff,0x222657,1.7f,0,2,3,-6,15,-16,14,-5,14,3,7,7,0,2);
                    Line(g,C(0xc1fcff),1.5f,3,1,10,-4);
                    Dot(g,white,11,0,1.35f);Dot(g,white,7,8,1.6f);
                    g.Restore(state);
                }
                Line(g,dark,3.7f,15,11,15,21); Dot(g,white,15,14,1.2f);
                break;
              case 5:
                Shape(g,0xffad46,0x52303f,1.6f,1,8,9,1,19,6,21,16,24,14,28,15,30,17,28,19,27,20,25,21,25,25,23,27,21,29,18,27,17,24,18,21,9,23,1,17,1,8);
                Line(g,C(0xfff0b2),3,4,13,8,18,12,19,17,19);
                Line(g,C(0xb6542b),1.5f,12,7,15,10,12,13,10,14);
                Line(g,C(0xb6542b),1.35f,17,10,18,13,16,15,15,15);
                Dot(g,white,5,10,2.95f);Dot(g,dark,5,10,1.9f);Dot(g,white,4.6f,9.4f,.8f);
                break;
            }
            var small=new Bitmap(side,side,PixelFormat.Format32bppArgb);
            using(var draw=Graphics.FromImage(small)){
                draw.InterpolationMode=InterpolationMode.HighQualityBicubic;draw.PixelOffsetMode=PixelOffsetMode.Half;
                draw.DrawImage(large,new Rectangle(0,0,side,side));
            }
            return small;
        }
    }
    static IntPtr MakePointer(int id,int n) {
        using(Bitmap b=ToyImage(id,n)){
            IntPtr h=b.GetHicon();
            CursorBits bits;
            try{if(!GetIconInfo(h,out bits))return IntPtr.Zero;}
            finally{DestroyIcon(h);}
            try {
                bits.icon=0;
                bits.x=(int)Math.Round(tips[id].X*n/32.0);
                bits.y=(int)Math.Round(tips[id].Y*n/32.0);
                return CreateIconIndirect(ref bits);
            } finally {DeleteObject(bits.color);DeleteObject(bits.mask);}
        }
    }
    // Windows can replace the image inside the same shared OCR_NORMAL handle.
    // Inspect the cursor bitmap, never the screen or the app-specific cursor
    // currently under the mouse (I-beam, link, resize, etc.).
    struct PointerStamp {
        public int x,y;
        public uint tip,edge;
        public bool Same(PointerStamp other) {
            return x==other.x && y==other.y && tip==other.tip && edge==other.edge;
        }
    }
    static PointerStamp? ReadPointer(IntPtr handle) {
        CursorBits bits;
        if(handle==IntPtr.Zero || !GetIconInfo(handle,out bits))return null;
        try {
            var stamp=new PointerStamp { x=bits.x,y=bits.y };
            if(bits.color==IntPtr.Zero) {
                stamp.tip=stamp.edge=UInt32.MaxValue; // monochrome scheme
                return stamp;
            }
            IntPtr context=CreateCompatibleDC(IntPtr.Zero);
            if(context==IntPtr.Zero)return null;
            try {
                IntPtr before=SelectObject(context,bits.color);
                if(before==IntPtr.Zero)return null;
                try {
                    stamp.tip=GetPixel(context,bits.x,bits.y);
                    stamp.edge=GetPixel(context,Math.Max(0,bits.x-2),bits.y);
                    if(stamp.tip==UInt32.MaxValue || stamp.edge==UInt32.MaxValue)return null;
                    return stamp;
                } finally { SelectObject(context,before); }
            } finally { DeleteDC(context); }
        } finally {
            if(bits.color!=IntPtr.Zero)DeleteObject(bits.color);
            if(bits.mask!=IntPtr.Zero)DeleteObject(bits.mask);
        }
    }
    static PointerStamp? ReadNormalPointer() {
        return ReadPointer(LoadSystemCursor(IntPtr.Zero,new IntPtr(NormalCursor)));
    }
    bool FollowingWithToy {
        get { return started && !test && !paused && !inRoom && !shuttingDown &&
                     !Disposing && !IsDisposed && toy!=0; }
    }
    static bool PointerChanged(PointerStamp? installed,PointerStamp? current) {
        // An inaccessible desktop (e.g. while locking) is not a reset.
        return current.HasValue && (!installed.HasValue || !installed.Value.Same(current.Value));
    }
    void CheckToyPointer() {
        if(!FollowingWithToy || clock.Elapsed.TotalSeconds<nextPointerCheck)return;
        nextPointerCheck=clock.Elapsed.TotalSeconds+1;
        if(!toyActive || PointerChanged(installedPointer,ReadNormalPointer()))ResumeToy();
    }
    // A failed automatic restore must never become a user choice of "arrow".
    void ResumeToy() {
        if(!FollowingWithToy || SwitchPointer(toy))return;
        retryDelay=Math.Min(8,Math.Max(1,retryDelay*2));
        nextPointerCheck=clock.Elapsed.TotalSeconds+retryDelay;
    }
    bool RestorePointer() {
        if(!toyActive)return true;
        if(!SystemParametersInfo(0x57,0,IntPtr.Zero,0))return false;
        toyActive=false;
        installedPointer=null;
        return true;
    }
    bool SwitchPointer(int id) {
        if(test || paused || !started || inRoom || shuttingDown)return true;
        if(id==0)return toyActive ? RestorePointer() : SystemParametersInfo(0x57,0,IntPtr.Zero,0);
        IntPtr pointer;
        try { pointer=MakePointer(id,Math.Max(32,Math.Min(256,SystemInformation.CursorSize.Width))); }
        catch(ExternalException) { return false; }
        if(pointer==IntPtr.Zero)return false;
        var expected=ReadPointer(pointer);
        if(!SetSystemCursor(pointer,NormalCursor))return false;
        toyActive=true;
        // Use the system's actual size/format. Keep the source stamp as a
        // fallback if the desktop becomes unavailable during installation.
        installedPointer=ReadNormalPointer() ?? expected;
        retryDelay=0;
        nextPointerCheck=clock.Elapsed.TotalSeconds+1;
        return true;
    }
    void ChooseToy(int id) {
        if(!SwitchPointer(id)){
            tray.ShowBalloonTip(3000,"喵标 Meowse","切换指针失败，保留当前选择。",ToolTipIcon.Warning);return;
        }
        toy=id; Check(toyMenu,toy); SaveToys();
        ready=false; previewPaw=0; demo="";
        yarnMenu.Enabled=toy==0; 
    }
    // Simulate menu previews, all five toys, dragging and the natural rest sequence.
    void TestTricks(Input input) {
        int n=count-coatEnd;
        if(n==0) {
            string dir=Environment.GetEnvironmentVariable("PAWCURSOR_TEST_FRAMES");
            for(int k=1;k<toys.Length;k++) {
                foreach(int width in new int[]{32,40,48,64}){
                    IntPtr h=MakePointer(k,width);
                    CursorBits bits;
                    if(h==IntPtr.Zero || !GetIconInfo(h,out bits))throw new InvalidDataException("Cursor creation failed");
                    var stamp=ReadPointer(h);
                    DestroyCursor(h); DeleteObject(bits.color); DeleteObject(bits.mask);
                    if(!stamp.HasValue || stamp.Value.x!=bits.x || stamp.Value.y!=bits.y)
                        throw new InvalidDataException("Cannot identify toy cursor "+k);
                    var reset=stamp.Value;
                    reset.x=reset.y=0;
                    var recolored=stamp.Value;
                    recolored.tip^=0xff;
                    if(PointerChanged(stamp,stamp) || PointerChanged(stamp,null) ||
                       !PointerChanged(stamp,reset) || !PointerChanged(stamp,recolored))
                        throw new InvalidDataException("Toy recovery mismatch "+k);
                    using(var icon=ToyImage(k,width)){
                        if(bits.icon!=0 || icon.GetPixel(bits.x,bits.y).A<210)throw new InvalidDataException("Invalid hotspot "+k);
                        if(k==1 && (bits.x!=width/2 || bits.y!=width/2 || icon.GetPixel(width*3/4,width*3/4).A>24))
                            throw new InvalidDataException("Laser centre or halo mismatch");
                        if(!String.IsNullOrEmpty(dir)&&Directory.Exists(dir))
                            icon.Save(Path.Combine(dir,"toy"+k+"-"+width+".png"),ImageFormat.Png);
                    }
                }
            }
        }
        coat=6; input.plain=true;
        input.reset=n%50==0; restMode=3;
        if(n>=600){
            int k=n-600, clip=k/DogFrames, slot=clip%dogActions.Length, t=k%DogFrames;
            dogStyle=clip/dogActions.Length;
            animal=1;toy=0;input.reset=t==0;
            // Replay the same clock per style for direct frame comparisons.
            input.time=100+slot*8+dogSeconds[slot]*t/(DogFrames-3);
            if(t==1)input.demo=dogActions[slot];
        }else if(n<400) {
            toy=0;if(n%50==2)input.demo=tricks[n/50];
        }else if(n<550){
            int t=(n-400)%30; input.reset=t==0;
            toy=1+(n-400)/30;
            if(t==3 || (toy==1 && (t==6 || t==9 || t==12)))input.press=1;
            if(toy==2&&t>=19){input.pointer.X+=(t-18)*8;input.drag=input.grab=true;}
        }else{
            toy=1; restMode=0; input.time+=(n-550)*.07;
        }
    }
    void SaveToys() {
        if(test)return;
        try { Directory.CreateDirectory(Path.GetDirectoryName(toyFile));
              File.WriteAllText(toyFile,toy+","+restMode+","+animal+","+dogStyle); }
        catch(IOException){} catch(UnauthorizedAccessException){}
    }
    void ToyMenus() {
        if(!test && File.Exists(toyFile)){
            try{
                string[] p=File.ReadAllText(toyFile).Split(',');
                int v;
                if(p.Length>=2 && int.TryParse(p[0],out v) && v>=0 && v<toys.Length)toy=v;
                if(p.Length>=2 && int.TryParse(p[1],out v) && v>=0 && v<4)restMode=v;
                if(p.Length>=3 && int.TryParse(p[2],out v) && v>=0 && v<species.Length)animal=v;
                if(p.Length>=4 && int.TryParse(p[3],out v) && v>=0 && v<dogStyles.Length)dogStyle=v;
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        toyMenu=Options("光标玩具",toys,ChooseToy);
        for(int i=1;i<toys.Length;i++)toyMenu.DropDownItems[i].Image=ToyImage(i,32);
        restMenu=Options("休息习惯",new[]{"自然轮换","揣爪趴着","伏低等猎物","原版休息"},delegate(int id){
            restMode=id;Check(restMenu,id);SaveToys();ready=false;
        });
        tricksMenu=Options("逗猫动作",trickNames,delegate(int id){demo=tricks[id];previewPaw=0;});
        Check(toyMenu,toy);Check(restMenu,restMode);
        yarnMenu.Enabled=toy==0;
    }
}

