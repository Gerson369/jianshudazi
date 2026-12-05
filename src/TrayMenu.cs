using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using Forms=System.Windows.Forms;

namespace Gerson.InputPet {
    sealed class TrayMenu : Forms.ContextMenuStrip {
        enum Glyph { Settings, Eye, Pause, Play, Refresh, Power }

        readonly Forms.ToolStripMenuItem visibility, pause, showArms, update;
        readonly Font menuFont, headingFont, versionFont;
        readonly Bitmap logo;
        float scale=1;
        bool keepUpdateMenuOpen;

        public TrayMenu(Action settings,Action toggle,Action setPaused,Action showcase,Action checkUpdate,Action exit){
            menuFont=new Font("Microsoft YaHei UI",9.5f);
            headingFont=new Font(menuFont.FontFamily,10,FontStyle.Bold);
            versionFont=new Font(menuFont.FontFamily,8.5f);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("body.png"))
            using(var source=new Bitmap(stream))logo=new Bitmap(source,112,91);
            Font=menuFont;ShowImageMargin=false;ShowCheckMargin=false;ShowItemToolTips=true;
            Renderer=new Rows(this);
            Items.Add(new Forms.ToolStripLabel(AppInfo.Name){Font=headingFont,AccessibleName=AppInfo.DisplayName});
            Items.Add(new Forms.ToolStripSeparator());
            AddAction("桌宠设置…",Glyph.Settings,settings);
            visibility=AddAction("隐藏桌宠",Glyph.Eye,toggle);
            pause=AddAction("暂停键鼠联动",Glyph.Pause,setPaused);
            showArms=AddAction("展示八爪",Glyph.Play,showcase);
            showArms.Visible=false;
            Items.Add(new Forms.ToolStripSeparator());
            update=AddAction("检查更新…",Glyph.Refresh,checkUpdate);
            AddAction("退出",Glyph.Power,exit);
        }
        Forms.ToolStripMenuItem AddAction(string text,Glyph glyph,Action action){
            var item=new Forms.ToolStripMenuItem(text){Tag=glyph,AccessibleName=text};
            item.Click+=(s,e)=>action();Items.Add(item);return item;
        }
        public void SetState(bool shown,bool paused,bool hasOctopus){
            visibility.AccessibleName=visibility.Text=shown?"隐藏桌宠":"显示桌宠";
            pause.AccessibleName=pause.Text=paused?"继续键鼠联动":"暂停键鼠联动";
            pause.Tag=paused?Glyph.Play:Glyph.Pause;
            showArms.Available=hasOctopus;
            showArms.Enabled=shown && !paused;
        }
        internal void SetUpdateStatus(string text,bool busy,string detail=null){
            update.AccessibleName=update.Text=text;
            update.AccessibleDescription=update.ToolTipText=detail;
            update.Enabled=!busy;
        }
        protected override void OnItemClicked(Forms.ToolStripItemClickedEventArgs e){
            keepUpdateMenuOpen=e.ClickedItem==update;
            try{base.OnItemClicked(e);}
            finally{keepUpdateMenuOpen=false;}
        }
        protected override void OnClosing(Forms.ToolStripDropDownClosingEventArgs e){
            if(keepUpdateMenuOpen && e.CloseReason==Forms.ToolStripDropDownCloseReason.ItemClicked)e.Cancel=true;
            base.OnClosing(e);
        }
        int Px(int units){return (int)Math.Round(units*scale);}
        protected override void OnOpening(CancelEventArgs e){
            using(var g=CreateGraphics())scale=g.DpiX/96f;
            int width=Px(192);
            MinimumSize=new Size(width,0);MaximumSize=new Size(width,0);
            Padding=new Forms.Padding(0,Px(4),0,Px(4));
            foreach(Forms.ToolStripItem item in Items){
                item.AutoSize=false;
                int height=item is Forms.ToolStripSeparator?7:item is Forms.ToolStripLabel?35:30;
                item.Size=new Size(width,Px(height));
            }
            UpdateCorners();
            base.OnOpening(e);
        }
        protected override void OnSizeChanged(EventArgs e){
            base.OnSizeChanged(e);
            UpdateCorners();
        }
        void UpdateCorners(){
            if(Width<20||Height<20||scale<=0)return;
            using(var shape=RoundRect(0,0,Width,Height,Px(8))){
                var old=Region;
                Region=new Region(shape);
                if(old!=null)old.Dispose();
            }
        }
        static GraphicsPath RoundRect(float x,float y,float w,float h,float r){
            float d=Math.Min(2*r,Math.Min(w,h));
            var p=new GraphicsPath();
            p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
            p.CloseFigure();return p;
        }
        sealed class Rows : Forms.ToolStripRenderer {
            readonly TrayMenu menu;
            const Forms.TextFormatFlags flags=Forms.TextFormatFlags.VerticalCenter|Forms.TextFormatFlags.SingleLine|
                Forms.TextFormatFlags.NoPadding|Forms.TextFormatFlags.NoPrefix|Forms.TextFormatFlags.EndEllipsis;
            static readonly Color paper=Color.FromArgb(251,250,246), ink=Color.FromArgb(43,52,43),
                secondary=Color.FromArgb(95,105,91),rule=Color.FromArgb(214,218,205), edge=Color.FromArgb(182,190,174),
                hover=Color.FromArgb(226,234,218), pressed=Color.FromArgb(209,223,200);
            public Rows(TrayMenu menu){this.menu=menu;}
            protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e){
                e.Graphics.Clear(Forms.SystemInformation.HighContrast?SystemColors.Menu:paper);
            }
            protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e){
                int w=e.ToolStrip.Width,h=e.ToolStrip.Height;
                if(w<2||h<2)return;
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var outline=RoundRect(.5f,.5f,w-1,h-1,menu.Px(8)))
                using(var pen=new Pen(Forms.SystemInformation.HighContrast?SystemColors.WindowText:edge))
                    e.Graphics.DrawPath(pen,outline);
            }
            protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e){
                var item=e.Item;
                if(!item.Enabled||(!item.Selected&&!item.Pressed))return;
                var color=Forms.SystemInformation.HighContrast?SystemColors.Highlight:item.Pressed?pressed:hover;
                int gap=menu.Px(1),inset=menu.Px(4)-item.Bounds.Left;
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var shape=RoundRect(inset,gap,menu.Width-2*menu.Px(4),item.Height-2*gap,menu.Px(5)))
                using(var brush=new SolidBrush(color))e.Graphics.FillPath(brush,shape);
            }
            protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e){
                var item=e.Item;
                bool header=item is Forms.ToolStripLabel,contrast=Forms.SystemInformation.HighContrast;
                var color=!item.Enabled?SystemColors.GrayText:contrast?
                    (!header&&item.Selected?SystemColors.HighlightText:SystemColors.MenuText):ink;
                int left=menu.Px(13)-item.Bounds.Left,right=menu.Width-menu.Px(13)-item.Bounds.Left,h=item.Height;
                int slot=menu.Px(22),glyph=menu.Px(17);
                var label=Rectangle.FromLTRB(left+slot+menu.Px(8),0,right,h);
                if(header){
                    int imageH=slot*menu.logo.Height/menu.logo.Width;
                    e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    e.Graphics.DrawImage(menu.logo,new Rectangle(left,(h-imageH)/2,slot,imageH));
                    string version="v"+AppInfo.Version;
                    int measured=menu.Px(56);
                    var number=Rectangle.FromLTRB(right-measured,0,right,h);
                    label.Width=Math.Max(0,number.Left-menu.Px(8)-label.Left);
                    Forms.TextRenderer.DrawText(e.Graphics,version,menu.versionFont,number,
                        contrast?color:secondary,flags|Forms.TextFormatFlags.Right);
                }else{
                    DrawGlyph(e.Graphics,(Glyph)item.Tag,color,
                        new Rectangle(left+(slot-glyph)/2,(h-glyph)/2,glyph,glyph));
                }
                Forms.TextRenderer.DrawText(e.Graphics,item.Text,item.Font,label,color,flags);
            }
            protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e){
                int pad=menu.Px(11)-e.Item.Bounds.Left;
                using(var pen=new Pen(Forms.SystemInformation.HighContrast?SystemColors.GrayText:rule))
                    e.Graphics.DrawLine(pen,pad,e.Item.Height/2,menu.Width-menu.Px(11)-e.Item.Bounds.Left-1,e.Item.Height/2);
            }
        }
        static void DrawGlyph(Graphics g,Glyph glyph,Color color,Rectangle box){
            var saved=g.Save();
            g.TranslateTransform(box.X,box.Y);g.ScaleTransform(box.Width/24f,box.Height/24f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(color,1.7f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                switch(glyph){
                case Glyph.Settings:
                    // Eight teeth on one continuous outline keep even line weight at menu size.
                    var teeth=new PointF[32];
                    var angles=new[]{-13,-8,8,13};
                    for(int i=0;i<teeth.Length;i++){
                        double a=(45*(i/4)+angles[i%4])*Math.PI/180;
                        float r=i%4==1||i%4==2?10:7.3f;
                        teeth[i]=new PointF(12+(float)Math.Cos(a)*r,12+(float)Math.Sin(a)*r);
                    }
                    g.DrawPolygon(p,teeth);g.DrawEllipse(p,8.7f,8.7f,6.6f,6.6f);break;
                case Glyph.Eye:
                    g.DrawBezier(p,1.6f,12,7,2.8f,17,2.8f,22.4f,12);
                    g.DrawBezier(p,1.6f,12,7,21.2f,17,21.2f,22.4f,12);
                    g.DrawEllipse(p,8.9f,8.9f,6.2f,6.2f);break;
                case Glyph.Pause:
                    g.DrawLine(p,8,4,8,20);g.DrawLine(p,16,4,16,20);break;
                case Glyph.Play:
                    g.DrawPolygon(p,new[]{new Point(7,4),new Point(20,12),new Point(7,20)});break;
                case Glyph.Refresh:
                    g.DrawArc(p,3,3,18,18,36,292);
                    g.DrawLines(p,new[]{new Point(15,7),new Point(20,7),new Point(20,2)});break;
                case Glyph.Power:
                    g.DrawLine(p,12,2,12,11);g.DrawArc(p,3.6f,3.5f,16.8f,17.5f,-53,286);break;
                }
            }
            g.Restore(saved);
        }
        protected override void Dispose(bool disposing){
            base.Dispose(disposing);
            if(disposing){logo.Dispose();headingFont.Dispose();versionFont.Dispose();menuFont.Dispose();}
        }
    }
}
