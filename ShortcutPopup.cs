using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// One compact picker for the keyboard and mouse. Selection is committed on click or Enter.
sealed class ShortcutPopup:UserControl {
    readonly ComboBox choices;
    readonly bool keys;
    int cursor;
    readonly Rectangle[] cells;
    ToolStripDropDown menu;
    readonly Timer fade=new Timer{Interval=16};
    public ShortcutPopup(ComboBox source){
        choices=source;keys=source.Items.Count==25;
        DoubleBuffered=true;TabStop=true;BackColor=Art.C(0x202029);
        cursor=Math.Max(0,source.SelectedIndex);
        AccessibleName=keys?"Choose keyboard shortcut":"Choose mouse shortcut";
        Size=keys?new Size(256,184):new Size(126,114);
        cells=new Rectangle[choices.Items.Count];
        for(int i=0;i<cells.Length;i++){
            cells[i]=keys && i>0?new Rectangle(10+40*((i-1)%6),48+32*((i-1)/6),36,28):
                keys?new Rectangle(10,10,87,28):new Rectangle(10,10+32*i,Width-20,30);
        }
    }
    internal static ShortcutPopup ShowFor(Control owner,ComboBox source){
        var view=new ShortcutPopup(source);
        var host=new ToolStripControlHost(view){Margin=Padding.Empty,Padding=Padding.Empty,AutoSize=false,Size=view.Size};
        var menu=new ToolStripDropDown{AutoSize=false,Padding=Padding.Empty,Margin=Padding.Empty,Size=view.Size,BackColor=view.BackColor};
        view.menu=menu;
        menu.Items.Add(host);
        menu.Closed+=(s,e)=>{
            view.fade.Stop();
            // WinForms reparents the popup after Closed has fired.
            if(owner.IsHandleCreated && !owner.IsDisposed)owner.BeginInvoke((Action)menu.Dispose);
        };
        if(SystemInformation.IsMenuAnimationEnabled){
            menu.Opacity=.35;
            view.fade.Tick+=(s,e)=>{
                menu.Opacity=Math.Min(1,menu.Opacity+.14);
                if(menu.Opacity>=.99){menu.Opacity=1;view.fade.Stop();}
            };
            view.fade.Start();
        }
        menu.Show(owner,new Point(owner.Width-view.Width,owner.Height+4));
        view.Focus();return view;
    }
    protected override void Dispose(bool disposing){if(disposing)fade.Dispose();base.Dispose(disposing);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var edge=new Pen(Art.C(0x484858)))g.DrawRectangle(edge,0,0,Width-1,Height-1);
        if(keys)Art.Txt(g,"Function keys",165,16,11,0xbfbdd0);
        using(var font=new Font("Segoe UI",12,GraphicsUnit.Pixel)){
            for(int i=0;i<cells.Length;i++){
                var r=cells[i];bool selected=i==choices.SelectedIndex;
                int fill=selected?0xe4dfff:i==cursor?0x474556:0x2a2a34;
                Art.Box(g,r.Left,r.Top,r.Width-1,r.Height-1,7,fill,fill,i==cursor?0xbcb4dd:fill);
                TextRenderer.DrawText(g,choices.Items[i].ToString(),font,r,Art.C(selected?0x19191f:0xe8e7f2),
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            }
        }
    }
    internal static bool Check(Control owner,ComboBox keyboard,ComboBox mouse){
        var keys=ShowFor(owner,keyboard);
        Application.DoEvents();
        if(!keys.Visible || keys.Hit(new Point(13,18))!=0 || keys.Hit(new Point(233,154))!=24)return false;
        keys.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,233,154,0));
        Application.DoEvents();
        if(keyboard.SelectedIndex!=24)return false;
        keyboard.SelectedIndex=0;
        var buttons=ShowFor(owner,mouse);
        Application.DoEvents();
        if(!buttons.Visible || buttons.Hit(new Point(23,48))!=1)return false;
        buttons.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,23,48,0));
        Application.DoEvents();
        if(mouse.SelectedIndex!=1)return false;
        mouse.SelectedIndex=0;
        return true;
    }
    internal int Hit(Point p){return Array.FindIndex(cells,r=>r.Contains(p));}
    protected override void OnMouseMove(MouseEventArgs e){
        int hit=Hit(e.Location);Cursor=hit<0?Cursors.Default:Cursors.Hand;
        if(hit>=0 && cursor!=hit){cursor=hit;Invalidate();}
    }
    void Pick(int i){choices.SelectedIndex=i;if(menu!=null)menu.Close();}
    protected override void OnMouseUp(MouseEventArgs e){
        int i=Hit(e.Location);if(i>=0 && e.Button==MouseButtons.Left)Pick(i);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        switch(key){
            case Keys.Escape:menu.Close();return true;
            case Keys.Enter:case Keys.Space:Pick(cursor);return true;
            case Keys.Down:cursor+=keys && cursor>0?6:1;break;
            case Keys.Up:cursor-=keys?6:1;break;
            case Keys.Left:cursor--;break;
            case Keys.Right:cursor++;break;
            default:return base.ProcessCmdKey(ref msg,key);
        }
        cursor=Math.Max(0,Math.Min(cells.Length-1,cursor));Invalidate();return true;
    }
}
