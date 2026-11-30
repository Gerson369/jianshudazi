using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using Forms=System.Windows.Forms;

namespace Gerson.InputPet {
    sealed class TrayMenu : Forms.ContextMenuStrip {
        readonly Forms.ToolStripMenuItem visibility,pause;
        readonly Font menuFont,headingFont;
        readonly Bitmap logo;
        sealed class Palette : Forms.ProfessionalColorTable {
            public override Color ToolStripDropDownBackground {get{return Color.FromArgb(251,249,244);}}
            public override Color MenuItemSelected {get{return Color.FromArgb(223,232,216);}}
            public override Color MenuItemBorder {get{return Color.FromArgb(193,208,185);}}
            public override Color MenuBorder {get{return Color.FromArgb(182,187,174);}}
        }
        sealed class Rows : Forms.ToolStripProfessionalRenderer {
            readonly Bitmap logo;
            readonly Color ink=Color.FromArgb(50,59,47);
            internal Rows(Bitmap logo):base(new Palette()){this.logo=logo;}
            protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e){
                var item=e.Item;
                int pad=Units(e.Graphics,12),icon=Units(e.Graphics,18),gap=Units(e.Graphics,10);
                int x=pad-item.Bounds.Left,h=item.Height;
                int end=Math.Min(item.Width-pad,item.Owner.ClientSize.Width-pad-item.Bounds.Left);
                var iconBox=new Rectangle(x,(h-icon)/2,icon,icon);
                var textBox=Rectangle.FromLTRB(x+icon+gap,0,end,h);
                var flags=Forms.TextFormatFlags.VerticalCenter|Forms.TextFormatFlags.SingleLine|Forms.TextFormatFlags.NoPadding|Forms.TextFormatFlags.NoPrefix;
                if(item is Forms.ToolStripLabel){
                    int height=icon*logo.Height/logo.Width;
                    e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    e.Graphics.DrawImage(logo,new Rectangle(x,(h-height)/2,icon,height));
                    Forms.TextRenderer.DrawText(e.Graphics,"v"+AppInfo.Version,item.Owner.Font,textBox,Color.DimGray,flags|Forms.TextFormatFlags.Right);
                }else{
                    DrawGlyph(e.Graphics,(string)item.Tag,iconBox);
                }
                Forms.TextRenderer.DrawText(e.Graphics,item.Text,item.Font,textBox,ink,flags);
            }
            void DrawGlyph(Graphics g,string symbol,Rectangle target){
                using(var path=new GraphicsPath())
                using(var family=new FontFamily("Segoe MDL2 Assets")){
                    path.AddString(symbol,family,0,24,Point.Empty,StringFormat.GenericTypographic);
                    var bounds=path.GetBounds();if(bounds.IsEmpty)return;
                    float scale=Math.Min(target.Width/bounds.Width,target.Height/bounds.Height);
                    float x=target.Left+(target.Width-bounds.Width*scale)/2-bounds.Left*scale;
                    float y=target.Top+(target.Height-bounds.Height*scale)/2-bounds.Top*scale;
                    using(var transform=new Matrix(scale,0,0,scale,x,y))
                    using(var brush=new SolidBrush(ink)){
                        path.Transform(transform);g.SmoothingMode=SmoothingMode.AntiAlias;g.FillPath(brush,path);
                    }
                }
            }
            protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e){
                int x=Units(e.Graphics,12)-e.Item.Bounds.Left;
                using(var pen=new Pen(Color.FromArgb(214,216,206)))
                    e.Graphics.DrawLine(pen,x,e.Item.Height/2,e.Item.Owner.Width-Units(e.Graphics,12)-e.Item.Bounds.Left,e.Item.Height/2);
            }
        }
        static int Units(Graphics g,int n){return (int)Math.Round(n*g.DpiX/96);}
        public TrayMenu(Action settings,Action toggle,Action setPaused,Action checkUpdate,Action exit){
            menuFont=new Font("Microsoft YaHei UI",10);headingFont=new Font(menuFont,FontStyle.Bold);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("body.png"))
            using(var source=new Bitmap(stream))logo=new Bitmap(source,96,78);
            Font=menuFont;ShowImageMargin=false;ShowCheckMargin=false;Renderer=new Rows(logo);
            Items.Add(new Forms.ToolStripLabel(AppInfo.Name){Font=headingFont,AccessibleName=AppInfo.DisplayName});
            Items.Add(new Forms.ToolStripSeparator());
            AddAction("桌宠设置…","\uE713",settings);
            visibility=AddAction("隐藏桌宠","\uE7B3",toggle);
            pause=AddAction("暂停键鼠联动","\uE769",setPaused);
            Items.Add(new Forms.ToolStripSeparator());
            AddAction("检查更新…","\uE895",checkUpdate);
            AddAction("退出","\uE7E8",exit);
        }
        protected override void OnOpening(CancelEventArgs e){
            using(var g=CreateGraphics()){
                Padding=new Forms.Padding(Units(g,4));
                foreach(Forms.ToolStripItem item in Items){
                    item.AutoSize=false;
                    int height=item is Forms.ToolStripSeparator?7:item is Forms.ToolStripLabel?37:33;
                    item.Size=new Size(Units(g,194),Units(g,height));
                }
            }
            base.OnOpening(e);
        }
        Forms.ToolStripMenuItem AddAction(string text,string symbol,Action action){
            var item=new Forms.ToolStripMenuItem(text){Tag=symbol,AccessibleName=text};
            item.Click+=(s,e)=>action();Items.Add(item);return item;
        }
        public void SetState(bool shown,bool paused){
            visibility.AccessibleName=visibility.Text=shown?"隐藏桌宠":"显示桌宠";
            pause.AccessibleName=pause.Text=paused?"继续键鼠联动":"暂停键鼠联动";
            pause.Tag=paused?"\uE768":"\uE769";
        }
        protected override void Dispose(bool disposing){
            base.Dispose(disposing);
            if(disposing){logo.Dispose();headingFont.Dispose();menuFont.Dispose();}
        }
    }
}

