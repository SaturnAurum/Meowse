using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

internal sealed partial class CatChatWindow {
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    static void ValidateFonts(Control c){
        // Force WinForms' native font conversion before WM_CREATE.
        c.Font.ToLogFont(new FontDescription());
        foreach(Control ch in c.Controls)ValidateFonts(ch);
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Auto)]
    sealed class FontDescription {
        public int height,width,escapement,orientation,weight;
        public byte italic,underline,strike,charset,outPrecision,clipPrecision,quality,family;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;
    }
    [STAThread]
    public static int Main(string[] args){
        try{
            SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            using(var win=new CatChatWindow()){
                var rect=new Rectangle(0,0,1920,1080);
                win.Arrange(1,rect);
                ValidateFonts(win);
                win.Opacity=0;
                win.OpenPlan+=delegate{
                    var plan=new CatPlan(null);var now=DateTime.Today.AddHours(9);
                    plan.Add("10:20 写报告，下午四点开会",now);
                    win.SetCards(plan.Cards(now),now,"",true);
                };
                for(int i=0;i<20;i++){
                    var screen=Screen.AllScreens[i%Screen.AllScreens.Length];
                    var area=screen.WorkingArea;
                    var pt=new Point(i%2==0?area.Left+3:area.Right-4,area.Top+area.Height/2);
                    win.SetPlan(i%2!=0);
                    win.OpenNear(pt);
                    Application.DoEvents();
                    if(!win.Visible || !win.entry.IsHandleCreated || !area.IntersectsWith(win.Bounds))
                        throw new Exception("Chat not visible on "+screen.DeviceName);
                    win.entry.Text="中文测试 "+i;
                    win.AddLine("cat","今天从哪件事开始？");
                    win.SetBusy(true);
                    win.SetBusy(false);
                    foreach(float f in new float[]{1f,1f,1.25f,1.5f,1.5f,2f,1f}){
                        win.Arrange(f,rect);
                        ValidateFonts(win);
                        using(var img=new Bitmap(win.Width,win.Height))win.DrawToBitmap(img,win.ClientRectangle);
                    }
                    win.Hide();
                }
            }
            Console.WriteLine("PASS native fonts, OpenNear × 20, chat, agenda, 140 relayouts at 100–200% DPI");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex.ToString());return 1;}
    }
}
