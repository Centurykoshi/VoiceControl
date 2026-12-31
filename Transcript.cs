using System;
using System.Drawing;
using System.Windows.Forms;

// A read-only page. Draw only text, without an edit handle or input chrome.
sealed class Transcript : Control {
    int offset, limit;
    const TextFormatFlags Layout = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix |
        TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl;
    public Transcript(){
        DoubleBuffered=true;
        AccessibleRole=AccessibleRole.StaticText;
        AccessibleName="Dictation";
        BackColor=Art.C(0x161619);
        ForeColor=Art.C(0xe5e5e5);
        Font=new Font("Segoe UI",14,GraphicsUnit.Pixel);
        SetBounds(38,457,371,61);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        Focus();base.OnMouseDown(e);
    }
    protected override void OnTextChanged(EventArgs e){
        base.OnTextChanged(e);
        AccessibleDescription=Text;
        limit=Math.Max(0,TextRenderer.MeasureText(Text,Font,new Size(Width,int.MaxValue),Layout).Height-Height);
        offset=limit;
        Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        offset=Math.Max(0,Math.Min(limit,offset-Math.Sign(e.Delta)*Font.Height*3));
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        TextRenderer.DrawText(e.Graphics,Text.Length==0?"Your words appear here as you speak.":Text,Font,new Rectangle(0,-offset,Width,Height+limit+2),Text.Length==0?Art.C(0xaaaab1):ForeColor,Layout);
    }
}
