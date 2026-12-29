using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

// Pet in the existing small layered window. No extra windows, screen captures,
// cursor confinement, keyboard hook or persistent system preference changes.
partial class DesktopCat
{
    const int PetKey=0x4620, PetEsc=0x4621, HotKeyMessage=0x312;
    const uint NoRepeat=0x4000;
    const int ExStyle=-20, PassThrough=0x20;
    [DllImport("user32.dll", SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll", EntryPoint="GetWindowLongW")] static extern int WindowStyle(IntPtr h,int index);
    [DllImport("user32.dll", EntryPoint="SetWindowLongW")] static extern int SetWindowStyle(IntPtr h,int index,int value);
    delegate IntPtr MouseCallback(int code,IntPtr message,IntPtr detail);
    [DllImport("user32.dll", EntryPoint="SetWindowsHookExW",SetLastError=true)]
    static extern IntPtr InstallMouseFilter(int id,MouseCallback callback,IntPtr module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr detail);
    [DllImport("user32.dll")] static extern IntPtr CopyIcon(IntPtr icon);
    [DllImport("user32.dll",EntryPoint="SetCursor")] static extern IntPtr SetPetCursor(IntPtr cursor);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

    ToolStripMenuItem openRoom;
    bool inRoom,shuttingDown,escRegistered,petReset,petTap,rightExit,petHotkey;
    static bool roomTest,petOnLaunch;
    static System.Threading.EventWaitHandle petRequest;
    string petShortcut="";
    int petRevision,petPixels;
    Point petOrigin;
    IntPtr petFilter;
    MouseCallback petButtons;
    double petStart;
    readonly IntPtr[] petHands = new IntPtr[3];
    int petHand=-1;
    bool petHeld,petMiddle,petDragged,petHome,petFlip;
    double petWheel,petLastTap,petMiddleStart;
    double petHandUntil;
    Point petLastPointer;
    Point petMiddleAt,petTapAt;
    int petDoubleTime,petDx,petDy;

    // All three gestures keep the same index-finger contact point. Draw at
    // four times the cursor resolution so a 32 px hand still has soft edges.
    const int FingerX=9,FingerY=4;
    static Bitmap HandImage(int pose,int n){
        using(var large=new Bitmap(n*4,n*4,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(large)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.ScaleTransform(n/8f,n/8f);
            var edge=C(0x563847);
            var crease=C(0xc57968);
            var light=C(0xffefdb);
            using(var skin=new GraphicsPath()){
                // Thumb, index finger, three progressively flexed fingers and wrist.
                skin.AddBezier(13,26,11,25,10,23,7,21);
                skin.AddBezier(7,21,6,20,4,17,2,15);
                skin.AddBezier(2,15,.4f,12,3,10.2f,5,11.6f);
                skin.AddBezier(5,11.6f,6,12,7.6f,13.4f,9,14.4f);
                skin.AddLine(9,14.4f,6.75f,5);
                skin.AddBezier(6.75f,5,5.95f,1.1f,10.35f,.55f,11.25f,3.7f);
                float notch=pose==2?13.28f:10.35f;
                skin.AddLine(11.25f,3.7f,13.15f,notch);
                float y=pose==0?2.65f:pose==1?6.8f:10.1f;
                float last=pose==0?9.4f:pose==1?10.8f:13;
                skin.AddLine(13.15f,notch,12.55f,y+1.4f);
                skin.AddBezier(12.55f,y+1.4f,12.1f,y-2.1f,16.9f,y-2.25f,17.1f,y+.95f);
                float valley=pose==2?14.19f:10.8f;
                skin.AddLine(17.1f,y+.95f,18.1f,valley);
                skin.AddLine(18.1f,valley,18.15f,y+3.6f);
                skin.AddBezier(18.15f,y+3.6f,17.96f,y+.34f,22.23f,y+.22f,22.53f,y+3.4f);
                valley=pose==2?15.14f:13.55f;
                skin.AddLine(22.53f,y+3.4f,22.8f,valley);
                skin.AddLine(22.8f,valley,23.18f,last+1.23f);
                skin.AddBezier(23.18f,last+1.23f,23.76f,last-1.66f,27.56f,last-1,27.36f,last+1.9f);
                skin.AddBezier(27.36f,last+1.9f,27.3f,17.52f,27.92f,20,25,24.5f);
                skin.AddLine(25,24.5f,25,27.4f);
                skin.AddLine(25,27.4f,13,28);
                skin.CloseFigure();
                using(var outline=new Pen(edge,1.33f))
                using(var gradient=new LinearGradientBrush(new PointF(12,0),new PointF(12,29),C(0xffdfbf),C(0xf2a185))){
                    outline.LineJoin=LineJoin.Round;
                    g.FillPath(gradient,skin);
                    g.DrawPath(outline,skin);
                }
                Line(g,light,1.15f,8.23f,4.53f,9.3f,9.2f);
                Line(g,light,1.0f,3.25f,13.2f,5.84f,15.45f);
                Line(g,crease,.86f,8.97f,15.44f,10.3f,15.55f,12.92f,16.95f,13.19f,19.4f);
                float arc=pose==2?16.86f:14;
                Line(g,crease,.76f,15.04f,arc,16.28f,arc-.29f,19.37f,arc-.07f,20.45f,arc+.76f);
            }
            int cuff=pose==2?0x78cfc0:0xb8acf7;
            Shape(g,cuff,0x503750,1.32f,12.4f,25.38f,
                16,25.7f,22,24.6f,25.22f,23.98f,
                27.23f,23.6f,27.75f,28.5f,26.08f,29.02f,
                22.97f,29.91f,16.32f,30.68f,13.49f,30.39f,
                11.82f,30.21f,10.62f,25.76f,12.4f,25.38f);
            Line(g,C(0xfff5ff),.85f,14,26.97f,17.56f,26.86f);
            Dot(g,C(0xfff9dd),24.38f,26.87f,1.03f);
            if(pose==2){
                // A small curved arrow above the bent fingers indicates orbit.
                var ink=C(0x17625e);
                Line(g,Color.White,3.67f,16.66f,5.96f,20.08f,1.7f,26.21f,2.44f,28.67f,7.31f);
                Line(g,Color.White,3.67f,28.67f,7.31f,25.28f,6.84f);
                Line(g,Color.White,3.67f,28.67f,7.31f,29.02f,3.83f);
                Line(g,ink,1.68f,16.66f,5.96f,20.08f,1.7f,26.21f,2.44f,28.67f,7.31f);
                Line(g,ink,1.68f,28.67f,7.31f,25.28f,6.84f);
                Line(g,ink,1.68f,28.67f,7.31f,29.02f,3.83f);
            }
            var result=new Bitmap(n,n,PixelFormat.Format32bppArgb);
            using(var dst=Graphics.FromImage(result)){
                dst.InterpolationMode=InterpolationMode.HighQualityBicubic;
                dst.PixelOffsetMode=PixelOffsetMode.Half;
                dst.DrawImage(large,new Rectangle(0,0,n,n));
            }
            return result;
        }
    }
    static IntPtr HandCursor(int pose,int n){
        using(var image=HandImage(pose,n)){
            IntPtr icon=image.GetHicon();
            CursorBits bits;
            try{if(!GetIconInfo(icon,out bits))return IntPtr.Zero;}
            finally{DestroyIcon(icon);}
            try{
                bits.icon=0;
                bits.x=(int)Math.Round(n*FingerX/32.0);
                bits.y=(int)Math.Round(n*FingerY/32.0);
                return CreateIconIndirect(ref bits);
            }finally{DeleteObject(bits.color);DeleteObject(bits.mask);}
        }
    }
    void ShowHand(int pose){
        if(petHand==pose || test)return;
        if(petHands[pose]==IntPtr.Zero)
            petHands[pose]=HandCursor(pose,Math.Max(32,Math.Min(256,SystemInformation.CursorSize.Width)));
        if(petHands[pose]==IntPtr.Zero)throw new Exception("无法创建手形光标");
        // SetSystemCursor consumes the copy. Keep our own handles for
        // WM_SETCURSOR and for later changes without allocating new bitmaps.
        IntPtr copy=CopyIcon(petHands[pose]);
        if(copy==IntPtr.Zero || !SetSystemCursor(copy,32512))
            throw new Exception("无法显示手形光标");
        toyActive=true;
        petHand=pose;
        SetPetCursor(petHands[pose]);
    }
    void ReleaseHands(){
        if(petHand>=0){
            petHand=-1;
            RestorePointer();
            Cursor.Current=Cursors.Default;
        }
        for(int i=0;i<petHands.Length;i++){
            if(petHands[i]!=IntPtr.Zero)DestroyCursor(petHands[i]);
            petHands[i]=IntPtr.Zero;
        }
    }

    void AddRoom(){
        openRoom=new ToolStripMenuItem("摸摸动物");
        openRoom.Enabled=false;
        menu.Items.Insert(0,openRoom);
        menu.Items.Insert(1,new ToolStripSeparator());
        openRoom.Click+=delegate{BeginInvoke((Action)TogglePet);};
    }
    void BindPetKey(){
        if(test)return;
        // Leave the mouse hand free, even on keyboards without a right Ctrl.
        petHotkey=RegisterHotKey(Handle,PetKey,NoRepeat|3,0x20);
        if(petHotkey)petShortcut="Ctrl+Alt+空格";
        else {
            petHotkey=RegisterHotKey(Handle,PetKey,NoRepeat|7,0x50);
            if(petHotkey)petShortcut="Ctrl+Alt+Shift+P";
        }
        openRoom.ShortcutKeyDisplayString=petShortcut;
        openRoom.Text="摸摸动物 · 右键或 Esc 返回";
        tray.Text=petHotkey ? "喵标 Meowse · "+petShortcut+" 摸摸动物" : "喵标 Meowse · 右键选择摸摸动物";
        if(!petHotkey)tray.ShowBalloonTip(3000,"喵标 Meowse","摸摸快捷键已被占用，请用托盘菜单。",ToolTipIcon.Info);
    }
    void ReleasePet(){
        shuttingDown=true;
        LeaveRoom();
        if(petHotkey && IsHandleCreated)UnregisterHotKey(Handle,PetKey);
        petHotkey=false;
    }
    bool PetMessage(ref Message m){
        if(m.Msg==HotKeyMessage){
            if(m.WParam.ToInt32()==PetKey){TogglePet();return true;}
            if(m.WParam.ToInt32()==PetEsc){LeaveRoom();return true;}
        }
        if(!inRoom)return false;
        if(m.Msg==0x84){m.Result=new IntPtr(1);return true;}
        if(m.Msg==0x20 && petHand>=0){
            SetPetCursor(petHands[petHand]);
            m.Result=new IntPtr(1);
            return true;
        }
        if(m.Msg==0x7e || m.Msg==0x11 || m.Msg==0x16 || (m.Msg==0x218 && m.WParam.ToInt32()==4))
            LeaveRoom();
        return false;
    }
    void ResetGestures(){
        petTap=rightExit=petHeld=petMiddle=petDragged=petHome=petFlip=false;
        petLastTap=double.NegativeInfinity;petWheel=0;
        var size=SystemInformation.DoubleClickSize;
        petDx=Math.Max(3,size.Width/2);
        petDy=Math.Max(3,size.Height/2);
        petDoubleTime=SystemInformation.DoubleClickTime;
    }
    bool Nearby(Point a,Point b){
        return Math.Abs((long)a.X-b.X)<=petDx && Math.Abs((long)a.Y-b.Y)<=petDy;
    }
    void PetInput(int m,Point at,int delta,double ms){
        // Button state is retained even though these events do not reach
        // the underlying window. Only cats have a rotatable model.
        if(m==0x205){rightExit=true;return;}
        if(m==0x201){
            petHeld=true;
            if(animal==0 && !petMiddle && ms-petLastTap<=petDoubleTime && Nearby(at,petTapAt)){
                petFlip=!petFlip;petTap=false;
                petLastTap=double.NegativeInfinity;
            }else{
                petTap=!petMiddle;
                petLastTap=ms;petTapAt=at;
            }
            return;
        }
        if(m==0x202){petHeld=false;return;}
        if(animal!=0)return;
        if(m==0x200){
            if(petMiddle && !Nearby(at,petMiddleAt))petDragged=true;
            if(petHeld && !Nearby(at,petTapAt))petLastTap=double.NegativeInfinity;
        }else if(m==0x207){
            petMiddle=true;petDragged=false;
            petMiddleAt=at;petMiddleStart=ms;
            petLastTap=double.NegativeInfinity;
        }else if(m==0x208){
            if(petMiddle && !petDragged && Nearby(at,petMiddleAt) && ms-petMiddleStart<=petDoubleTime){
                petHome=true;petWheel=0;
            }
            petMiddle=false;
        }else if(m==0x20a || m==0x20e){
            petWheel+=delta/120.0;
        }
    }
    // A temporary mouse filter for petting only. Movement passes through;
    // dragging needs coordinates and scrolling needs the signed wheel delta.
    // Exit on the right button UP so neither half reaches the underlying app.
    IntPtr PetMouse(int code,IntPtr msg,IntPtr detail){
        int m=msg.ToInt32();
        if(code<0 || !inRoom || m<0x200 || m>0x20e || (m==0x200 && !petHeld && !petMiddle))
            return CallNextHookEx(IntPtr.Zero,code,msg,detail);
        Point at=Point.Empty;
        int delta=0;
        if(detail!=IntPtr.Zero){
            if(m==0x20a || m==0x20e)delta=Marshal.ReadInt16(detail,10);
            else if(m==0x200 || m==0x201 || m==0x207 || m==0x208)
                at=new Point(Marshal.ReadInt32(detail,0),Marshal.ReadInt32(detail,4));
        }
        PetInput(m,at,delta,clock.Elapsed.TotalMilliseconds);
        return m==0x200 ? CallNextHookEx(IntPtr.Zero,code,msg,detail) : new IntPtr(1);
    }
    void TogglePet(){
        if(shuttingDown || IsDisposed || !started)return;
        if(inRoom){LeaveRoom();return;}
        if(test)return;
        if(Down(1)||Down(2)||Down(4)){
            tray.ShowBalloonTip(1800,"喵标 Meowse","先松开鼠标，再切换摸摸模式。",ToolTipIcon.Info);
            return;
        }
        try {
            Point p=Cursor.Position;
            uint dx,dy;
            double density=GetDpiForMonitor(MonitorFromPoint(p,2),0,out dx,out dy)==0?dx/96.0:1;
            var bounds=Screen.FromPoint(p).WorkingArea;
            petPixels=Math.Min(Math.Min(bounds.Height,bounds.Width),
                Math.Min(920,(int)Math.Round(new[]{324,432,540}[selected]*density)));
            // Anchor the animal's head under the initial pointer, with room
            // left for the paws, ears and long tail at the edge of a screen.
            petOrigin=new Point(
                Math.Max(bounds.Left,Math.Min(bounds.Right-petPixels,p.X-petPixels/2)),
                Math.Max(bounds.Top,Math.Min(bounds.Bottom-petPixels,p.Y-(int)(petPixels*(animal==0?.39:.48)))));
            HideCaption();
            if(chat!=null)chat.Hide();
            inRoom=true;ready=false;petRevision++;petReset=true;
            ResetGestures();petStart=clock.Elapsed.TotalSeconds;
            petLastPointer=p;petHandUntil=0;
            laserClicks=wheel=previewPaw=0;demo="";effects.Stop();
            if(!RestorePointer())throw new Exception("当前光标无法恢复");
            escRegistered=RegisterHotKey(Handle,PetEsc,NoRepeat,27);
            if(!escRegistered && !petHotkey)throw new Exception("退出键被占用");
            petButtons=PetMouse;
            petFilter=InstallMouseFilter(14,petButtons,GetModuleHandle(null),0);
            if(petFilter==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
            ShowHand(0);
            SetWindowStyle(Handle,ExStyle,WindowStyle(Handle,ExStyle)&~PassThrough);
            timer.Interval=15;
            openRoom.Text="结束摸摸 · 右键或 Esc 返回";
            tray.Text=animal==0?"摸摸猫咪 · 滚轮或中键拖动旋转，双击翻肚，中键点按回正，右键或 Esc 返回":"摸摸动物 · 右键或 Esc 返回";
        }catch(Exception ex){
            LeaveRoom();
            tray.ShowBalloonTip(3500,"喵标 Meowse","不能进入摸摸模式，已恢复鼠标。"+ex.Message,ToolTipIcon.Warning);
        }
    }
    void LeaveRoom(){
        if(!inRoom)return;
        inRoom=false;petRevision++;
        if(petFilter!=IntPtr.Zero){UnhookWindowsHookEx(petFilter);petFilter=IntPtr.Zero;}
        if(escRegistered && IsHandleCreated)UnregisterHotKey(Handle,PetEsc);
        escRegistered=false;
        ReleaseHands();
        effects.Stop();
        if(test || shuttingDown || IsDisposed || Disposing || !IsHandleCreated)return;
        SetWindowStyle(Handle,ExStyle,WindowStyle(Handle,ExStyle)|PassThrough);
        Cursor.Current=Cursors.Default;
        openRoom.Text="摸摸动物 · 右键或 Esc 返回";
        tray.Text=petHotkey ? "喵标 Meowse · "+petShortcut+" 摸摸动物" : "喵标 Meowse · 右键选择摸摸动物";
        if(!paused && toy!=0 && !SwitchPointer(toy))ChooseToy(0);
        if(paused)Hide();
        ready=false;wheel=laserClicks=priorButtons=0;dragging=false;previewPaw=0;demo="";
        timer.Interval=paused?160:15;
    }
    string PetCommand(int n,int x,int y,bool tap,bool reset,double time,bool packet=false,bool orbit=false){
        return String.Format(CultureInfo.InvariantCulture,
            "{0}({1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15})",
            packet?"petPacket":"petFrame",animal,coat,n,n/216.0,x,y,tap?1:0,reset?1:0,time,dogStyle,
            petHeld?1:0,orbit?1:0,petWheel,petHome?1:0,petFlip?1:0);
    }
    async Task PetTick(){
        if(rightExit || (!escRegistered && Down(27))){LeaveRoom();return;}
        if(drawing)return;
        int revision=petRevision;
        drawing=true;
        try {
            var p=Cursor.Position;
            bool orbit=animal==0 && (petMiddle || Down(16));
            int x=p.X-petOrigin.X,y=p.Y-petOrigin.Y;
            double now=clock.Elapsed.TotalSeconds-petStart;
            // Follow a glide over the pet as well as an explicit press. Let the
            // gesture linger through small pauses without swapping cursors rapidly.
            bool glide=!petReset && p!=petLastPointer && x>=0 && x<side && y>=0 && y<side &&
                bitmap!=null && bitmap.GetPixel(x,y).A>175;
            petLastPointer=p;
            if(orbit || petWheel!=0){
                ShowHand(2);petHandUntil=now+.11;
            }else if(petHeld || petTap || glide){
                ShowHand(1);petHandUntil=now+.21;
            }else if(now>=petHandUntil)ShowHand(0);
            string cmd=PetCommand(petPixels,x,y,petTap,petReset,now,true,orbit);
            petTap=petReset=petFlip=petHome=false;
            petWheel=0;
            string result=await view.ExecuteScriptAsync(cmd);
            if(!inRoom || revision!=petRevision || IsDisposed)return;
            if(networkRequests!=0 || result=="null")throw new InvalidDataException("无法绘制动物");
            EnsureSurface(petPixels);
            string packet=result.Trim('"');
            int split=packet.IndexOf('|');
            if(split<0)throw new InvalidDataException("摸摸数据不完整");
            ReadFrame(packet.Substring(split+1));
            if(animal==0 && split>0)effects.Pet(packet.Substring(0,split));
            var size=new Size(side,side);
            var src=Point.Empty;
            var blend=new Blend{opacity=255,alpha=1};
            if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref petOrigin,ref size,dc,ref src,0,ref blend,2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            if(!Visible)Show();
            if(clock.Elapsed.TotalSeconds>raise) {
                SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x13);
                raise=clock.Elapsed.TotalSeconds+1;
            }
            timer.Interval=24;
        } catch(Exception ex){
            if(inRoom && revision==petRevision){
                LeaveRoom();tray.ShowBalloonTip(3000,"喵标 Meowse","摸摸模式已退出，鼠标已恢复。"+ex.Message,ToolTipIcon.Warning);
            }
        } finally{drawing=false;}
    }
    static void CheckHandShapes(string dir){
        for(int i=0;i<3;i++){
            foreach(int n in new[]{32,48,64,96}){
                IntPtr hand=HandCursor(i,n);
                if(hand==IntPtr.Zero)throw new InvalidDataException("Hand creation failed");
                CursorBits bits;
                try{
                    if(!GetIconInfo(hand,out bits))throw new InvalidDataException("Hand info failed");
                }finally{DestroyCursor(hand);}
                DeleteObject(bits.color);DeleteObject(bits.mask);
                using(var image=HandImage(i,n)){
                    if(bits.icon!=0 || bits.x!=(int)Math.Round(n*FingerX/32.0) ||
                        bits.y!=(int)Math.Round(n*FingerY/32.0) ||
                        image.GetPixel(bits.x,bits.y).A<210 || image.GetPixel(0,0).A!=0)
                        throw new InvalidDataException("Hand hotspot "+i);
                    if(n==32 && !String.IsNullOrEmpty(dir)&&Directory.Exists(dir))
                        image.Save(Path.Combine(dir,"hand"+i+".png"),ImageFormat.Png);
                }
            }
        }
    }
    void CheckPetGestures(){
        animal=0;
        ResetGestures();
        Point a=new Point(-10,40),b=new Point(-10+petDx+10,62);
        PetInput(0x201,a,0,0);
        if(!petTap || !petHeld || petFlip)throw new InvalidDataException("Left press");
        PetInput(0x202,a,0,1);
        PetInput(0x201,a,0,2);
        if(!petFlip || petTap)throw new InvalidDataException("Flip");
        PetInput(0x202,a,0,3);
        petFlip=false;
        PetInput(0x201,a,0,4);
        PetInput(0x200,b,0,5);
        PetInput(0x202,a,0,6);
        PetInput(0x201,a,0,7);
        if(petFlip)throw new InvalidDataException("Dragging must not count as double click");
        PetInput(0x202,a,0,8);
        PetInput(0x207,a,0,20);
        if(!petMiddle || petHeld)throw new InvalidDataException("Orbit");
        PetInput(0x200,b,0,21);
        PetInput(0x208,a,0,22);
        if(petMiddle || petHome)throw new InvalidDataException("Drag release");
        PetInput(0x207,a,0,23);
        PetInput(0x208,a,0,24);
        if(!petHome)throw new InvalidDataException("Return to front");
        IntPtr data=Marshal.AllocHGlobal(32);
        try{
            Marshal.WriteInt16(data,10,-120);
            PetMouse(0,new IntPtr(0x20a),data);
            Marshal.WriteInt16(data,10,30);
            PetMouse(0,new IntPtr(0x20e),data);
            if(petWheel!=-.75 || !PetCommand(432,16,32,false,false,1,true,true).EndsWith(",0,1,-0.75,1,0)"))
                throw new InvalidDataException("Wheel units");
        }finally{Marshal.FreeHGlobal(data);}
        ResetGestures();
        animal=1;
        PetInput(0x207,a,0,110);
        PetInput(0x20a,a,120,111);
        if(petMiddle || petWheel!=0)throw new InvalidDataException("Dog orbit");
        ResetGestures();
    }
    async Task CheckPet(){
        CheckTalk();
        await CheckClaw();
        foreach(string cue in new[]{"purr","trill","mew","question"}){
            effects.Pet(cue);
            if(!effects.Tested.Contains("pet_"+cue))throw new InvalidDataException("Pet audio "+cue);
        }
        effects.Pet("stop");
        string report=await view.ExecuteScriptAsync("(()=>{try{return checkPet()}catch(e){return String(e)+e.stack}})()");
        Console.WriteLine("Petting checks "+report);
        if(report.Trim('"').Split(',').Length!=1+dogStyles.Length)throw new InvalidDataException("Petting test: "+report);
        string dir=Environment.GetEnvironmentVariable("PAWCURSOR_TEST_FRAMES");
        CheckHandShapes(dir);
        EnsureSurface(432);
        string priorDog=null;
        for(int variant=0;variant<=dogStyles.Length;variant++){
            animal=variant==0?0:1;
            dogStyle=variant==0?0:variant-1;
            string png="";
            for(int k=0;k<3;k++){
                png=await view.ExecuteScriptAsync(PetCommand(432,216,213,k==1,k==0,1+k*.12));
                ReadFrame(png.Trim('"'));
            }
            if(bitmap.GetPixel(0,0).A!=0 || bitmap.GetPixel(side-1,side-1).A!=0)
                throw new InvalidDataException("Unexpected background");
            if(animal==1){
                if(png==priorDog)throw new InvalidDataException("Petting showed the same husky twice");
                priorDog=png;
            }
            if(!String.IsNullOrEmpty(dir)&&Directory.Exists(dir))
                bitmap.Save(Path.Combine(dir,"pet"+variant+".png"),ImageFormat.Png);
        }
        // Check exit routing without installing any input filter or global shortcut.
        inRoom=true;
        CheckPetGestures();
        animal=0;
        string packet=(await view.ExecuteScriptAsync(PetCommand(432,216,213,false,true,1,true))).Trim('"');
        int separator=packet.IndexOf('|');
        if(separator<0 || !packet.Substring(separator+1).StartsWith("iVBORw0KGgo"))
            throw new InvalidDataException("Pet packet");
        ReadFrame(packet.Substring(separator+1));
        if(PetMouse(0,new IntPtr(0x201),IntPtr.Zero)==IntPtr.Zero || !petTap ||
            PetMouse(0,new IntPtr(0x20a),IntPtr.Zero)==IntPtr.Zero ||
            PetMouse(0,new IntPtr(0x205),IntPtr.Zero)==IntPtr.Zero || !rightExit)
            throw new InvalidDataException("Pet buttons");
        await PetTick();
        if(inRoom || networkRequests!=0)throw new InvalidDataException("Pet return");
        inRoom=true;
        var exit=Message.Create(Handle,HotKeyMessage,new IntPtr(PetEsc),IntPtr.Zero);
        if(!PetMessage(ref exit) || inRoom)throw new InvalidDataException("Esc");
        inRoom=true;
        var toggle=Message.Create(Handle,HotKeyMessage,new IntPtr(PetKey),new IntPtr(0x200003));
        if(!PetMessage(ref toggle) || inRoom)throw new InvalidDataException("Shortcut");
        Console.WriteLine("Pet PNG / hand cursors / flip / drag / wheel / right click / Esc / toggle / offline PASS");
    }
}
