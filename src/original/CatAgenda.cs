using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// A separate local-only composer. Switching pages never transfers a draft
// between the work list and the online chat.
internal sealed partial class CatChatWindow
{
    public event Func<string,bool> WriteTask;
    public event Action<string> TaskAction;
    public event Action OpenPlan;
    const string PlanNotice="仅存本机 · 输入时间和任务，可用 Shift + Enter 分行";
    readonly ActionButton agendaToggle=new ActionButton(3,"今日计划");
    readonly Panel deck=new Panel { AutoScroll=true,BackColor=Paper,TabStop=false };
    readonly Label hint=new Label { BackColor=Color.White,ForeColor=Muted,AutoEllipsis=true,Cursor=Cursors.IBeam };
    bool planning,remindersOn=true;
    string planText="",talkText="",planMessage="";
    DateTime planDate;
    CatPlan.Card[] cards=new CatPlan.Card[0];
    public bool Planning{get{return planning;}}
    int Completed(){
        int n=0;
        foreach(var card in cards)if(card.Done)n++;
        return n;
    }
    string ProgressText(){
        return planDate.ToString("M 月 d 日")+"   ·   已完成 "+Completed()+" / "+cards.Length;
    }
    void SetupAgenda(){
        agendaToggle.Click+=delegate{SetPlan(!planning);};
        agendaToggle.TabIndex=4;
        deck.Visible=hint.Visible=false;
        hint.Text="例如  15:00 整理评审意见";
        hint.Click+=delegate{entry.Focus();};
        entry.TextChanged+=delegate{hint.Visible=planning&&entry.TextLength==0&&!entry.Focused;};
        entry.GotFocus+=delegate{hint.Visible=false;};
        entry.LostFocus+=delegate{hint.Visible=planning&&entry.TextLength==0;};
        Controls.AddRange(new Control[]{agendaToggle,deck,hint});
        hint.BringToFront();
    }
    public void SetPlan(bool show){
        if(show==planning){if(show && OpenPlan!=null)OpenPlan();return;}
        if(entry.Composing)return;
        if(show)talkText=entry.Text;else planText=entry.Text;
        planning=show;
        entry.Clear();entry.Text=planning?planText:talkText;entry.SelectionStart=entry.Text.Length;
        entry.ClearUndo();
        send.AccessibleName=send.Text=planning?"记下":"发送";
        clear.Visible=feed.Visible=!planning;
        agendaToggle.AccessibleName=agendaToggle.Text=planning?"回到聊天":"今日计划";
        deck.Visible=planning;
        if(planning && OpenPlan!=null)OpenPlan();
        ArrangeAgenda();CanSend();Invalidate(true);entry.Focus();
    }
    public void SetCards(CatPlan.Card[] next,DateTime date,string message,bool reminders){
        if(IsDisposed)return;
        cards=next;planDate=date;remindersOn=reminders;
        if(message!=null){
            planMessage=message.Contains("只能留在内存")?"当前只能在内存中记事，重启后可能丢失。":message.Replace("\r","").Trim().Split('\n')[0];
            if(planMessage.Length>50)planMessage=planMessage.Substring(0,49)+"…";
        }
        if(planning){FillDeck();Invalidate();}
    }
    void ArrangeAgenda(){
        agendaToggle.Font=button;agendaToggle.unit=factor;
        agendaToggle.SetBounds((planning?close.Left:clear.Left)-D(92),D(18),D(84),D(32));
        deck.SetBounds(D(12),D(86),Width-D(24),field.Top-D(131));
        hint.Font=body;
        hint.SetBounds(entry.Left+1,entry.Top,entry.Width-2,D(22));
        hint.Visible=planning&&entry.TextLength==0&&!entry.Focused;
        if(planning)FillDeck();
    }
    // Each card has real focusable controls for keyboard users.
    sealed class CardButton : Button {
        readonly int style;
        readonly float scale;
        readonly bool done;
        bool over;
        public CardButton(int kind,string text,float f,bool completed){
            style=kind;scale=f;done=completed;
            Text=text;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
            TabStop=true;Cursor=Cursors.Hand;BackColor=Color.White;
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        }
        protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;
            bool hot=over||(Focused&&ShowFocusCues);
            if(style==0){
                float mid=Width/2f,r=9.3f*scale;
                var disk=new RectangleF(mid-r,Height/2f-r,2*r,2*r);
                if(done)using(var b=new SolidBrush(Teal))g.FillEllipse(b,disk);
                using(var p=new Pen(done||hot?Teal:Color.FromArgb(185,175,163),scale*1.6f))g.DrawEllipse(p,disk);
                if(done||hot)using(var p=new Pen(done?Color.White:Teal,scale*1.9f)){
                    p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
                    float y=Height/2f;
                    g.DrawLines(p,new[]{new PointF(mid-r*.52f,y),new PointF(mid-r*.14f,y+r*.36f),new PointF(mid+r*.54f,y-r*.39f)});
                }
            }else{
                var fill=style==1?(hot?Color.FromArgb(193,225,214):Color.FromArgb(224,240,233)):
                    hot?Color.FromArgb(232,224,211):Color.FromArgb(246,242,235);
                Box(g,new RectangleF(0,0,Width-1,Height-1),9*scale,fill,Edge,0);
                LabelAt(g,Text,Font,style==1?Teal:Muted,ClientRectangle,true);
            }
        }
    }
    sealed class TaskRow : Panel {
        readonly CatChatWindow host;
        readonly CatPlan.Card card;
        readonly int index;
        public TaskRow(CatChatWindow page,CatPlan.Card c,int id,int w){
            host=page;index=id;card=c;BackColor=Paper;DoubleBuffered=true;
            Size=new Size(w,host.D(75));
            AccessibleName=id+" "+c.Title+" "+c.Status;
            Make(0,8,32,"",c.Done?"重开":"完成");
            if(!c.Done){
                Make(1,44,51,c.Started?"暂停":"开始",c.Started?"暂停":"开始");
                Make(2,101,72,"推迟 10 分","推迟");
            }
        }
        void Make(int style,int left,int width,string label,string command){
            var b=new CardButton(style,label,host.factor,card.Done){Font=host.small};
            b.AccessibleName=command+" "+card.Title;
            b.SetBounds(host.D(left),host.D(style==0?6:39),host.D(width),host.D(style==0?31:26));
            b.Click+=delegate{host.Act(command+" "+index+(command=="推迟"?" 10分钟":""));};
            Controls.Add(b);
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            Box(g,new RectangleF(1,1,Width-3,Height-3),host.D(13),Color.White,
                card.Started?Color.FromArgb(146,190,178):Edge,host.factor);
            int left=host.D(44),end=Width-host.D(14);
            string time=card.Due.ToString("HH:mm");
            LabelAt(g,time,host.button,card.Done?Muted:Teal,new Rectangle(end-host.D(46),host.D(8),host.D(46),host.D(26)),true);
            LabelAt(g,index+"  "+card.Title,host.body,card.Done?Muted:Ink,
                new Rectangle(left,host.D(8),end-left-host.D(55),host.D(26)),false);
            bool warned=card.Status=="已提醒"||card.Status=="已催过";
            int start=card.Done?left:end-host.D(55);
            LabelAt(g,card.Status,host.small,warned?Color.FromArgb(173,73,47):card.Started||card.Done?Teal:Muted,
                new Rectangle(start,host.D(40),host.D(55),host.D(24)),!card.Done);
        }
    }
    void Act(string command){
        if(TaskAction!=null)TaskAction(command);
    }
    void FillDeck(){
        int scroll=-deck.AutoScrollPosition.Y;
        deck.SuspendLayout();
        deck.AutoScrollPosition=Point.Empty;
        while(deck.Controls.Count>0)deck.Controls[0].Dispose();
        int pitch=D(82),total=pitch*cards.Length;
        int w=deck.Width-(total>deck.Height?SystemInformation.VerticalScrollBarWidth+D(3):0);
        if(cards.Length==0){
            var empty=new Label{Text="今天我值班，你列单。\n\n15:00  写项目报告\n16:30  回邮件\n20:00  陪猫玩十分钟",
                Font=body,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Muted,BackColor=Paper,Size=deck.Size};
            deck.Controls.Add(empty);
        }
        for(int i=0;i<cards.Length;i++){
            var row=new TaskRow(this,cards[i],i+1,w){Location=new Point(0,i*pitch),TabIndex=i};
            deck.Controls.Add(row);
        }
        deck.AutoScrollMinSize=new Size(0,total);
        deck.ResumeLayout(true);
        deck.AutoScrollPosition=new Point(0,Math.Max(0,Math.Min(scroll,total-deck.Height)));
    }
    void PaintAgenda(Graphics g){
        int left=D(16),w=Width-2*left;
        var track=new RectangleF(left,D(71),w,D(5));
        Box(g,track,D(2.5f),Edge,Edge,0);
        int done=Completed();
        if(done>0){track.Width=(float)w*done/cards.Length;Box(g,track,D(2.5f),Teal,Teal,0);}
        string words=!remindersOn?"已暂停催办，托盘菜单可以恢复":planMessage.Length>0?planMessage:
            cards.Length>0&&done==cards.Length?"全交差啦。我的下巴可以给你挠三分钟。":"到点我会叫你。五分钟不理我，我可要再催了。";
        TextRenderer.DrawText(g,words,small,new Rectangle(left,deck.Bottom+D(1),w,D(41)),Muted,
            TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|
            TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }
}
