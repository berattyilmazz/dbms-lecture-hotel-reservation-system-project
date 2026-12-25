using System.Data;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace HotelReservation;

// A picker lives inside the existing rounded field. Its flyout is part of the same window.
internal abstract class DeskPicker : Control
{
    private Flyout? panel;
    private bool over;
    protected int D(int n) => LogicalToDeviceUnits(n);
    protected abstract Flyout CreateFlyout();
    protected DeskPicker()
    {
        SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.ComboBox;
    }
    public override Size GetPreferredSize(Size proposedSize) => new(D(120),D(30));
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over=true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over=false; Invalidate(); }
    protected override void OnClick(EventArgs e) { base.OnClick(e); Toggle(); }
    protected override bool IsInputKey(Keys key) => (key & Keys.KeyCode) is Keys.Down or Keys.Up || base.IsInputKey(key);
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is Keys.Enter or Keys.Space or Keys.F4 or Keys.Down or Keys.Up or (Keys.Alt | Keys.Down))
        { Toggle(); return true; }
        return base.ProcessCmdKey(ref msg,keyData);
    }
    internal void Toggle()
    {
        if(panel!=null) { panel.Dismiss(); return; }
        if(FindForm() is not Form host || Parent == null) return;
        Focus();
        var popup=CreateFlyout();
        panel=popup;
        popup.Disposed+=(_,_)=>{panel=null;if(!IsDisposed)Invalidate();};
        popup.Open(host,this);
        Invalidate();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing) panel?.Dispose();
        base.Dispose(disposing);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.Clear(HotelTheme.Paper);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        int cx=Width-D(13), cy=Height/2;
        bool active=panel!=null || over;
        if(active)
        {
            using var b=new SolidBrush(HotelTheme.Sand);
            g.FillEllipse(b,cx-D(12),cy-D(12),D(24),D(24));
        }
        using var pen=new Pen(HotelTheme.Khaki,Math.Max(1.4f,DeviceDpi/70f)) { LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round };
        if(this is DeskDate)
        {
            g.DrawRectangle(pen,cx-D(7),cy-D(6),D(14),D(13));
            g.DrawLine(pen,cx-D(7),cy-D(2),cx+D(7),cy-D(2));
            foreach(int x in new[]{cx-D(4),cx+D(4)})g.DrawLine(pen,x,cy-D(8),x,cy-D(5));
        }
        else
        {
            int dy=panel==null?D(2):-D(2);
            g.DrawLines(pen,new Point[]{new(cx-D(5),cy-dy),new(cx,cy+dy),new(cx+D(5),cy-dy)});
        }
        bool empty=Text.Length==0;
        int iconWidth = this is DeskChoice { DisplayMember: "Name" }
            ? HotelCells.DrawRoomIcon(g,Text,ClientRectangle,D(18),false) : 0;
        TextRenderer.DrawText(g,empty?Ui.T("Select "+AccessibleName?.ToLowerInvariant()):this is DeskChoice list?list.DisplayText:Text,Font,
            new Rectangle(iconWidth,0,Math.Max(1,Width-D(29)-iconWidth),Height),empty?Color.FromArgb(115,101,86):HotelTheme.Ink,
            TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
    }
}

internal abstract class Flyout : Panel, IMessageFilter
{
    private Form? host;
    private DeskPicker? source;
    protected int D(int n)=>LogicalToDeviceUnits(n);
    protected static readonly Color Edge=Color.FromArgb(161,147,122);
    protected static readonly Color Muted=Color.FromArgb(112,99,84);
    protected static readonly TextFormatFlags Center=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
    protected abstract Size Desired(int width);
    protected virtual void Ready() => Focus();
    protected abstract bool Navigate(Keys key);
    protected Flyout()
    {
        SetStyle(ControlStyles.Selectable,true);
        TabStop=true;
        DoubleBuffered=true;
        BackColor=HotelTheme.Paper;
        Cursor=Cursors.Hand;
    }
    internal void Open(Form owner,DeskPicker origin)
    {
        host=owner;
        source=origin;
        Font=origin.Font;
        var input=origin.Parent!;
        var box=owner.RectangleToClient(input.RectangleToScreen(input.ClientRectangle));
        Visible=false;
        owner.Controls.Add(this);
        BringToFront();
        Size size=Desired(box.Width);
        int pad=D(7);
        int width=Math.Min(size.Width,owner.ClientSize.Width-2*pad);
        int height=Math.Min(size.Height,owner.ClientSize.Height-2*pad);
        int left=Math.Clamp(box.Left,pad,owner.ClientSize.Width-width-pad);
        int top=box.Bottom+pad;
        if(top+height+pad>owner.ClientSize.Height && box.Top>owner.ClientSize.Height-box.Bottom)
            top=box.Top-pad-height;
        top=Math.Clamp(top,pad,owner.ClientSize.Height-height-pad);
        SetBounds(left,top,width,height);
        using var path=new GraphicsPath();
        int r=D(24);
        path.AddArc(0,0,r,r,180,90); path.AddArc(width-r,0,r,r,270,90);
        path.AddArc(width-r,height-r,r,r,0,90); path.AddArc(0,height-r,r,r,90,90); path.CloseFigure();
        Region=new Region(path);
        Visible=true;
        owner.Deactivate+=CloseOnChange;
        owner.ClientSizeChanged+=CloseOnChange;
        origin.VisibleChanged+=CloseOnChange;
        Application.AddMessageFilter(this);
        Ready();
    }
    private void CloseOnChange(object? sender,EventArgs e)=>Dismiss(false);
    public void Dismiss(bool restore=true)
    {
        if(IsDisposed||Disposing)return;
        var field=source;
        Dispose();
        if(restore && field?.CanFocus==true)field.Focus();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing && host!=null)
        {
            Application.RemoveMessageFilter(this);
            host.Deactivate-=CloseOnChange;
            host.ClientSizeChanged-=CloseOnChange;
            if(source!=null)source.VisibleChanged-=CloseOnChange;
            host=null;
        }
        base.Dispose(disposing);
    }
    public bool PreFilterMessage(ref Message m)
    {
        if(host==null || IsDisposed)return false;
        if(m.Msg is 0x201 or 0x204 or 0x207 or 0xA1 or 0xA4)
        {
            var p=Control.MousePosition;
            if(!ClientRectangle.Contains(PointToClient(p)))
            {
                var parent=source?.Parent;
                bool repeated=parent!=null && parent.ClientRectangle.Contains(parent.PointToClient(p));
                Dismiss(repeated);
                return repeated;
            }
        }
        if(m.Msg==0x20A)
        {
            if(!ClientRectangle.Contains(PointToClient(Control.MousePosition))) Dismiss(false);
            else
            {
                Point at=PointToClient(Control.MousePosition);
                OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,at.X,at.Y,unchecked((short)(m.WParam.ToInt64()>>16))));
                return true;
            }
        }
        if(m.Msg==0x100 && ContainsFocus)
        {
            Keys key=(Keys)m.WParam.ToInt32();
            if(key==Keys.Escape || key==Keys.F4){Dismiss();return true;}
            if(key==Keys.Tab){var f=source;Dismiss();f?.FindForm()?.SelectNextControl(f,!Control.ModifierKeys.HasFlag(Keys.Shift),true,true,true);return true;}
            return Navigate(key);
        }
        return false;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        RoundedShape.Draw(e.Graphics,ClientRectangle,HotelTheme.Paper,Edge,1,D(12));
    }
}

internal sealed class DeskDate : DeskPicker
{
    private DateTime value=DateTime.Today;
    public DeskDate(){Text=value.ToString("dd.MM.yyyy");}
    public DateTime Value
    {
        get=>value;
        set
        {
            if(this.value==value.Date)return;
            this.value=value.Date;
            Text=this.value.ToString("dd.MM.yyyy");
            Invalidate();
            ValueChanged?.Invoke(this,EventArgs.Empty);
        }
    }
    public event EventHandler? ValueChanged;
    protected override Flyout CreateFlyout()=>new StayCalendar(Value,d=>Value=d);
}

internal sealed class StayCalendar : Flyout
{
    private readonly DateTime chosen;
    private DateTime cursor;
    private readonly Action<DateTime> select;
    private int hovered=-1;
    private static CultureInfo English=>Ui.Culture;
    private readonly Font heading=new("Georgia",13);
    private readonly Font small=new("Segoe UI",9);
    internal StayCalendar(DateTime day,Action<DateTime> select)
    {
        chosen=cursor=day;this.select=select;
        AccessibleName="Calendar";
        AccessibleRole=AccessibleRole.Table;
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){heading.Dispose();small.Dispose();}
        base.Dispose(disposing);
    }
    protected override Size Desired(int width)=>new(D(300),D(324));
    private DateTime First=>new(cursor.Year,cursor.Month,1);
    private int Start=>((int)First.DayOfWeek+6)%7;
    private Rectangle Cell(int index)
    {
        int x=D(10),w=Width-2*x,h=(Height-D(120))/6;
        return new Rectangle(x+index%7*w/7,D(75)+index/7*h,w/7,h);
    }
    private Rectangle Prev=>new(D(10),D(8),D(32),D(32));
    private Rectangle Next=>new(Width-D(42),D(8),D(32),D(32));
    private Rectangle Today=>new(D(10),Height-D(39),Width-D(20),D(32));
    private int Hit(Point p)
    {
        if(Prev.Contains(p))return 50;
        if(Next.Contains(p))return 51;
        if(Today.Contains(p))return 52;
        for(int i=Start;i<Start+DateTime.DaysInMonth(cursor.Year,cursor.Month);i++)
            if(Cell(i).Contains(p))return i;
        return -1;
    }
    private void MoveBy(int days,int months=0)
    {
        try {
            var next=cursor.AddMonths(months).AddDays(days);
            if(next.Year>=1753 && next.Year<=9998)cursor=next;
        } catch(ArgumentOutOfRangeException) { return; }
        Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e)=>MoveBy(0,-Math.Sign(e.Delta));
    private void Choose(DateTime day){Dismiss();select(day);}
    protected override bool Navigate(Keys key)
    {
        switch(key)
        {
            case Keys.Left: MoveBy(-1); break;
            case Keys.Right: MoveBy(1); break;
            case Keys.Up: MoveBy(-7); break;
            case Keys.Down: MoveBy(7); break;
            case Keys.PageUp: MoveBy(0,-1); break;
            case Keys.PageDown: MoveBy(0,1); break;
            case Keys.Home: cursor=DateTime.Today; Invalidate(); break;
            case Keys.Space: case Keys.Enter: Choose(cursor); break;
            default:return false;
        }
        return true;
    }
    protected override void OnMouseMove(MouseEventArgs e){int hit=Hit(e.Location);if(hit!=hovered){hovered=hit;Invalidate();}}
    protected override void OnMouseLeave(EventArgs e){hovered=-1;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if(e.Button!=MouseButtons.Left)return;
        int hit=Hit(e.Location);
        if(hit==50 || hit==51)MoveBy(0,hit==50?-1:1);
        else if(hit==52)Choose(DateTime.Today);
        else if(hit>=0)Choose(First.AddDays(hit-Start));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        TextRenderer.DrawText(g,cursor.ToString("MMMM yyyy",English),heading,
            new Rectangle(Prev.Right,Prev.Top,Next.Left-Prev.Right,Prev.Height),HotelTheme.Khaki,Center);
        using var pen=new Pen(HotelTheme.Khaki,Math.Max(1.4f,DeviceDpi/64f));
        foreach(int side in new[]{-1,1})
        {
            var r=side<0?Prev:Next;
            if(hovered==(side<0?50:51)) RoundedShape.Draw(g,r,HotelTheme.Sand,Edge,0);
            int x=r.Left+r.Width/2,y=r.Top+r.Height/2;
            g.DrawLines(pen,new Point[]{new(x-side*D(2),y-D(5)),new(x+side*D(3),y),new(x-side*D(2),y+D(5))});
        }
        for(int i=0;i<7;i++)
        {
            var r=Cell(i);r.Y=D(44);r.Height=D(28);
            TextRenderer.DrawText(g,English.DateTimeFormat.AbbreviatedDayNames[(i+1)%7],small,r,Muted,Center);
        }
        for(int d=1;d<=DateTime.DaysInMonth(cursor.Year,cursor.Month);d++)
        {
            DateTime date=First.AddDays(d-1);
            int i=Start+d-1;
            var r=Cell(i);
            int z=Math.Min(r.Width,r.Height)-D(2);
            var circle=new Rectangle(r.X+(r.Width-z)/2,r.Y+(r.Height-z)/2,z,z);
            bool active=date==chosen;
            RoundedShape.Draw(g,circle,active?HotelTheme.Khaki:i==hovered?HotelTheme.Sand:HotelTheme.Paper,
                HotelTheme.Khaki,date==cursor&&!active?2:date==DateTime.Today?1:0);
            TextRenderer.DrawText(g,d.ToString(),Font,r,active?HotelTheme.Paper:HotelTheme.Ink,Center);
        }
        RoundedShape.Draw(g,Today,hovered==52?Color.FromArgb(227,213,196):HotelTheme.Sand,Edge,0);
        TextRenderer.DrawText(g,Ui.T("Today")+"   ·   "+DateTime.Today.ToString("dd.MM.yyyy"),small,Today,HotelTheme.Khaki,Center);
    }
}
internal sealed class DeskChoice : DeskPicker
{
    private int index=-1;
    public string DisplayMember {get;set;}="";
    public string ValueMember {get;set;}="";
    public List<object> Items {get;}=new();
    public event EventHandler? SelectedIndexChanged;
    public DataTable DataSource
    {
        set
        {
            Items.Clear();
            foreach(DataRowView row in value.DefaultView)Items.Add(row);
            index=-1;
            Text="";
            if(Items.Count>0)SelectedIndex=0;
            Invalidate();
        }
    }
    private string LabelOf(object item)=>Convert.ToString(item is DataRowView row?row[DisplayMember]:item)??"";
    public int SelectedIndex
    {
        get=>index;
        set
        {
            if(index==value || value>=Items.Count || value< -1)return;
            index=value;
            Text=index<0?"":LabelOf(Items[index]);
            Invalidate();
            SelectedIndexChanged?.Invoke(this,EventArgs.Empty);
        }
    }
    public object? SelectedItem=>index<0?null:Items[index];
    public object? SelectedValue
    {
        get=>SelectedItem is DataRowView row?row[ValueMember]:SelectedItem;
        set=>SelectedIndex=Items.FindIndex(o=>Equals(o is DataRowView row?row[ValueMember]:o,value));
    }
    internal string DisplayText=>DisplayMember=="FullName"?Text:Ui.T(Text);
    protected override Flyout CreateFlyout()=>new ChoiceMenu(Items.Select(x=>DisplayMember=="FullName"?LabelOf(x):Ui.T(LabelOf(x))).ToArray(),index,
        i=>SelectedIndex=i,AccessibleName=="Customer"?"No customers yet. Add one in Customers.":"No options available.",
        DisplayMember=="Name" ? Items.Select(LabelOf).ToArray() : null);
}

internal sealed class ChoiceMenu : Flyout
{
    private readonly string[] labels;
    private readonly string empty;
    private readonly int chosen;
    private readonly Action<int> select;
    private readonly TextBox? search;
    private List<int> filtered;
    private int top, cursor, hovered=-1;
    private int Header=>search==null?D(7):D(48);
    private int Row=>D(35);
    private int Rows=>Math.Max(1,Math.Min(7,labels.Length));
    private readonly string[]? roomTypes;
    internal ChoiceMenu(string[] labels,int chosen,Action<int> select,string empty,string[]? roomTypes=null)
    {
        this.roomTypes=roomTypes;
        this.labels=labels;this.chosen=chosen;this.select=select;this.empty=empty;
        AccessibleRole=AccessibleRole.List;
        filtered=Enumerable.Range(0,labels.Length).ToList();
        cursor=Math.Max(0,chosen);
        top=Math.Max(0,cursor-Rows+1);
        if(labels.Length>7)
        {
            search=new TextBox{BorderStyle=BorderStyle.None,AccessibleName="Search",PlaceholderText=Ui.T("Search"),
                BackColor=HotelTheme.Paper,ForeColor=HotelTheme.Ink};
            Controls.Add(search);
            search.TextChanged+=(_,_)=>{
                filtered=Enumerable.Range(0,labels.Length).Where(i=>labels[i].Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)).ToList();
                top=cursor=0;hovered=-1;Invalidate();
            };
        }
    }
    protected override Size Desired(int width)=>new(Math.Max(width,D(254)),Header+Rows*Row+D(labels.Length==0?28:7));
    protected override void Ready()
    {
        if(search==null)base.Ready();
        else { search.SetBounds(D(16),D(14),Width-D(32),search.PreferredHeight);search.Focus(); }
    }
    private void Pick(int i)
    {
        if(i<0||i>=filtered.Count)return;
        int result=filtered[i];Dismiss();select(result);
    }
    protected override bool Navigate(Keys key)
    {
        switch(key)
        {
            case Keys.Up: cursor--;break;
            case Keys.Down: cursor++;break;
            case Keys.PageUp: cursor-=Rows;break;
            case Keys.PageDown: cursor+=Rows;break;
            case Keys.Home: cursor=0;break;
            case Keys.End: cursor=filtered.Count-1;break;
            case Keys.Enter: Pick(cursor);return true;
            default:return false;
        }
        cursor=Math.Clamp(cursor,0,Math.Max(0,filtered.Count-1));
        top=Math.Clamp(top,Math.Max(0,cursor-Rows+1),cursor);
        hovered=-1;Invalidate();return true;
    }
    private int Hit(int y)=>y<Header || y>=Header+Rows*Row ? -1 : top+(y-Header)/Row;
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left)Pick(Hit(e.Y));}
    protected override void OnMouseMove(MouseEventArgs e){int n=Hit(e.Y);if(n!=hovered){hovered=n;Invalidate();}}
    protected override void OnMouseLeave(EventArgs e){hovered=-1;Invalidate();}
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        top=Math.Clamp(top-Math.Sign(e.Delta)*3,0,Math.Max(0,filtered.Count-Rows));
        cursor=top;hovered=Hit(e.Y);Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g=e.Graphics;
        if(search!=null){using var line=new Pen(HotelTheme.Sand);g.DrawLine(line,D(12),Header-D(5),Width-D(12),Header-D(5));}
        if(filtered.Count==0)
        {
            TextRenderer.DrawText(g,Ui.T(labels.Length==0?empty:"No matches"),Font,
                new Rectangle(D(14),Header,Width-D(28),Height-Header-D(7)),Muted,
                TextFormatFlags.WordBreak|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
            return;
        }
        for(int i=top;i<Math.Min(filtered.Count,top+Rows);i++)
        {
            int idx=filtered[i];
            var r=new Rectangle(D(7),Header+(i-top)*Row,Width-D(16),Row-D(2));
            bool active=idx==chosen;
            if(active || i==(hovered>=0?hovered:cursor))
                RoundedShape.Draw(g,r,active?HotelTheme.Khaki:HotelTheme.Sand,Edge,0,D(10));
            r.Inflate(-D(10),0);r.Width-=D(22);
            if(roomTypes != null)
            {
                int offset=HotelCells.DrawRoomIcon(g,roomTypes[idx],r,D(18),active);
                r.X+=offset;
                r.Width-=offset;
            }
            TextRenderer.DrawText(g,labels[idx],Font,r,active?HotelTheme.Paper:HotelTheme.Ink,
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            if(active)TextRenderer.DrawText(g,"✓",Font,new Rectangle(r.Right,r.Top,D(22),r.Height),HotelTheme.Paper,Center);
        }
        if(filtered.Count>Rows)
        {
            int h=Rows*Row,z=Math.Max(D(18),h*Rows/filtered.Count);
            RoundedShape.Draw(g,new Rectangle(Width-D(7),Header+top*(h-z)/(filtered.Count-Rows),D(4),z),Edge,Edge,0);
        }
    }
}
