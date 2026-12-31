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
        BackColor=Art.C(Art.Space);
        ForeColor=Art.C(0xe5e5e5);
        Font=new Font("Segoe UI",20,GraphicsUnit.Pixel);
        SetBounds(432,95,436,278);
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
        TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(0,-offset,Width,Height+limit+2),ForeColor,Layout);
    }
}
