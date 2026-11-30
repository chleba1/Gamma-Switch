using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

public sealed class GammaSwitch : Form
{
    [DllImport("user32.dll", SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(IntPtr dc,[Out] ushort[] ramp);
    [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr dc,ushort[] ramp);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);

    readonly GammaSlider strength = new GammaSlider();
    readonly Label number = new Label { AutoSize=true };
    readonly Label status = new Label { AutoSize=true, MaximumSize=new Size(740,0) };
    readonly Button selectKey = new ModernButton {Text="Select key", Size=new Size(100,34)};
    readonly ModeSwitch modeSwitch = new ModeSwitch();
    Picker picker;
    readonly NotifyIcon tray;
    readonly System.Windows.Forms.Timer preview = new System.Windows.Forms.Timer {Interval=70};
    readonly string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GammaSwitch","settings.txt");
    ushort[] normal;
    Keys active;
    int hotkeyId;
    bool exiting;

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length!=0 && args[0]=="--check")
        {
            using(var slider=new GammaSlider())
            using(var toggle=new ModeSwitch())
            using(var bitmap=new Bitmap(slider.Width,slider.Height))
            {
                slider.Value=GammaSlider.High;
                slider.DrawToBitmap(bitmap,slider.ClientRectangle);
                toggle.DrawToBitmap(bitmap,toggle.ClientRectangle);
                toggle.Night=true;
                toggle.DrawToBitmap(bitmap,toggle.ClientRectangle);
            }
            using(var dialog=new Picker(Keys.F9,delegate { return true; }))
                foreach(Control child in dialog.Controls)
                {
                    if(child.Right>dialog.ClientSize.Width || child.Bottom>dialog.ClientSize.Height) return 2;
                    var keycap=child as KeyCap;
                    if(keycap!=null && !keycap.LabelFits())
                        throw new InvalidOperationException("Clipped key label: "+keycap.AccessibleName);
                }
            IntPtr dc=GetDC(IntPtr.Zero);
            try { return dc!=IntPtr.Zero && GetDeviceGammaRamp(dc,new ushort[768]) ? 0 : 1; }
            finally { if(dc!=IntPtr.Zero) ReleaseDC(IntPtr.Zero,dc); }
        }
        bool first;
        using(var single = new Mutex(true,@"Local\GammaSwitchDesktop",out first))
        {
            if(!first)
            {
                MessageBox.Show("Gamma Switch is already running. Open it from the notification area.","Gamma Switch");
                return 0;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var app=new GammaSwitch()) Application.Run(app);
            single.ReleaseMutex();
        }
        return 0;
    }

    GammaSwitch()
    {
        Text="Gamma Switch";
        using(var iconStream=new MemoryStream(Convert.FromBase64String("__GAMMA_SWITCH_ICON__"))) using(var icon=new Icon(iconStream)) Icon=(Icon)icon.Clone();
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoSize=true;
        AutoSizeMode=AutoSizeMode.GrowAndShrink;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        var layout=new FlowLayoutPanel {FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,Padding=new Padding(12)};
        var controls=Row();
        var minimize=new ModernButton {Text="Minimize to tray",Size=new Size(126,34)};
        selectKey.Click+=delegate {
            using(var dialog=new Picker(active, PickKey))
            {
                picker=dialog;
                try { dialog.ShowDialog(this); }
                finally { picker=null; }
            }
        };
        modeSwitch.Click+=delegate { Toggle(); };
        minimize.Click+=delegate { HideToTray(); };
        controls.Controls.AddRange(new Control[]{modeSwitch,selectKey,minimize});
        layout.Controls.Add(controls);
        var light=Row();
        number.Margin=new Padding(4,12,3,3);
        light.Controls.AddRange(new Control[]{new Label {Text="Night strength",AutoSize=true,Margin=new Padding(3,12,3,3)},strength,number});
        layout.Controls.Add(light);
        layout.Controls.Add(status);
        Controls.Add(layout);
        Darken(this);

        var menu=new ContextMenuStrip {BackColor=Surface,ForeColor=Foreground,RenderMode=ToolStripRenderMode.System};
        menu.Items.Add("Open Gamma Switch",null,delegate { Show(); WindowState=FormWindowState.Normal; Activate(); });
        menu.Items.Add("Toggle day / night",null,delegate { Toggle(); });
        menu.Items.Add("Exit",null,delegate { exiting=true; Close(); });
        tray=new NotifyIcon {Icon=Icon,Text="Gamma Switch",ContextMenuStrip=menu,Visible=true};
        tray.DoubleClick+=delegate { Show(); WindowState=FormWindowState.Normal; Activate(); };
        Resize+=delegate { if(WindowState==FormWindowState.Minimized) HideToTray(); };
        strength.ValueChanged+=delegate {
            UpdateNumber();
            if(normal!=null && !preview.Enabled) preview.Start();
        };
        strength.MouseUp+=delegate { Save(); };
        strength.KeyUp+=delegate { Save(); };
        preview.Tick+=delegate { preview.Stop(); if(normal!=null) ApplyNight(); };
        Load+=delegate {
            Keys initial=Keys.F9;
            try {
                if(File.Exists(settings)) {
                    string[] saved=File.ReadAllLines(settings);
                    int value;
                    if(saved.Length>0 && int.TryParse(saved[0],out value)) initial=(Keys)value;
                    if(saved.Length>1 && int.TryParse(saved[1],out value)) strength.Value=Math.Max(strength.Minimum,Math.Min(strength.Maximum,value));
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            UpdateNumber();
            Bind(initial);
        };
    }

    static FlowLayoutPanel Row()
    {
        return new FlowLayoutPanel {AutoSize=true,WrapContents=false,Margin=new Padding(0)};
    }

    static readonly Color Background=Color.FromArgb(22,26,34);
    static readonly Color Surface=Color.FromArgb(39,47,61);
    static readonly Color Foreground=Color.FromArgb(235,240,247);
    static readonly Color Accent=Color.FromArgb(126,185,255);

    static void Pill(Graphics graphics, Rectangle bounds, int radius, Color fill)
    {
        using(var path=new GraphicsPath())
        using(var brush=new SolidBrush(fill))
        {
            int diameter=radius*2;
            path.AddArc(bounds.Left,bounds.Top,diameter,diameter,180,90);
            path.AddArc(bounds.Right-diameter,bounds.Top,diameter,diameter,270,90);
            path.AddArc(bounds.Right-diameter,bounds.Bottom-diameter,diameter,diameter,0,90);
            path.AddArc(bounds.Left,bounds.Bottom-diameter,diameter,diameter,90,90);
            path.CloseFigure();
            graphics.FillPath(brush,path);
        }
    }

    class ModernButton : Button
    {
        protected bool hovered;
        protected override void OnMouseEnter(EventArgs e) { hovered=true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered=false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Background);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Pill(e.Graphics,new Rectangle(0,0,Width-1,Height-1),7,
                hovered ? Color.FromArgb(56,68,86) : Surface);
            TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Foreground,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-4,-4));
        }
    }

    sealed class ModeSwitch : ModernButton
    {
        public bool Night;

        public ModeSwitch()
        {
            Size=new Size(90,34);
            AccessibleName="Day and night gamma";
            AccessibleDescription="Switch between day and night gamma.";
            AccessibleRole=AccessibleRole.CheckButton;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(Background);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int half=Width/2;
            int cy=Height/2;
            int left=half/2;
            int right=half+left;
            var selected=Night ? Color.FromArgb(64,94,151) : Color.FromArgb(113,78,38);
            Pill(g,new Rectangle(0,0,Width-1,Height-1),Height/2-1,hovered ? Color.FromArgb(53,65,83) : Surface);
            Pill(g,new Rectangle(Night ? half : 3,3,half-3,Height-7),Height/2-4,selected);
            using(var sun=new Pen(Night ? Foreground : Color.FromArgb(255,217,144),1.5f))
            using(var moon=new SolidBrush(Night ? Color.FromArgb(206,227,255) : Foreground))
            using(var cutout=new SolidBrush(Night ? selected : (hovered ? Color.FromArgb(53,65,83) : Surface)))
            {
                g.DrawEllipse(sun,left-4,cy-4,8,8);
                for(int ray=0;ray<8;ray++)
                {
                    double angle=ray*Math.PI/4;
                    float x=(float)Math.Cos(angle), y=(float)Math.Sin(angle);
                    g.DrawLine(sun,left+6*x,cy+6*y,left+8*x,cy+8*y);
                }
                g.FillEllipse(moon,right-7,cy-7,14,14);
                g.FillEllipse(cutout,right-2,cy-9,12,12);
            }
            if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4));
        }
    }

    sealed class GammaSlider : Control
    {
        public const int Low=105, High=160;
        public int Minimum {get {return Low;}}
        public int Maximum {get {return High;}}
        int value=125;
        public event EventHandler ValueChanged;

        public GammaSlider()
        {
            Size=new Size(270,34);
            TabStop=true;
            AccessibleName="Night strength";
            AccessibleRole=AccessibleRole.Slider;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable | ControlStyles.ResizeRedraw,true);
        }

        public int Value
        {
            get {return value;}
            set
            {
                int next=Math.Max(Low,Math.Min(High,value));
                if(next==this.value) return;
                this.value=next;
                Invalidate();
                if(ValueChanged!=null) ValueChanged(this,EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(Background);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int mid=Height/2;
            int x=12+(Width-24)*(Value-Low)/(High-Low);
            Pill(g,new Rectangle(12,mid-2,Width-24,4),2,Color.FromArgb(83,97,118));
            if(x>=16) Pill(g,new Rectangle(12,mid-2,x-12,4),2,Accent);
            using(var rim=new SolidBrush(Color.FromArgb(63,78,100))) g.FillEllipse(rim,x-9,mid-9,18,18);
            using(var thumb=new SolidBrush(Accent)) g.FillEllipse(thumb,x-5,mid-5,10,10);
            if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-2,-2));
        }

        void Slide(int x) { Value=Low+(int)Math.Round((High-Low)*(x-12)/(double)Math.Max(1,Width-24)); }
        protected override void OnMouseDown(MouseEventArgs e) { if(e.Button==MouseButtons.Left) { Focus(); Capture=true; Slide(e.X); } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if(Capture && e.Button==MouseButtons.Left) Slide(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { if(Capture && e.Button==MouseButtons.Left) { Slide(e.X); Capture=false; } base.OnMouseUp(e); }
        protected override bool IsInputKey(Keys key) { return key==Keys.Left || key==Keys.Right || key==Keys.Home || key==Keys.End || base.IsInputKey(key); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch(e.KeyCode)
            {
                case Keys.Left: Value--; break;
                case Keys.Right: Value++; break;
                case Keys.Home: Value=Low; break;
                case Keys.End: Value=High; break;
                default: base.OnKeyDown(e); return;
            }
            e.Handled=true;
            base.OnKeyDown(e);
        }
    }

    static void Darken(Control control)
    {
        control.BackColor=Background;
        control.ForeColor=Foreground;
        var form=control as Form;
        if(form!=null)
        {
            form.HandleCreated+=delegate { DarkTitleBar(form.Handle); };
            if(form.IsHandleCreated) DarkTitleBar(form.Handle);
        }
        var button=control as Button;
        if(button!=null)
        {
            button.FlatStyle=FlatStyle.Flat;
            button.BackColor=Surface;
            button.FlatAppearance.BorderColor=Color.FromArgb(77,91,111);
            button.FlatAppearance.MouseOverBackColor=Color.FromArgb(51,71,98);
        }
        foreach(Control child in control.Controls) Darken(child);
    }

    static void DarkTitleBar(IntPtr window)
    {
        int enabled=1;
        if(DwmSetWindowAttribute(window,20,ref enabled,sizeof(int))!=0)
            DwmSetWindowAttribute(window,19,ref enabled,sizeof(int));
    }

    sealed class KeyCap : Button
    {
        const TextFormatFlags LabelFormat=TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        readonly string label;

        public KeyCap(string label)
        {
            this.label=label;
            AccessibleName=label;
            Font=new Font("Segoe UI",8);
        }

        public bool LabelFits()
        {
            return TextRenderer.MeasureText(label,Font,Size.Empty,LabelFormat).Width<=ClientSize.Width-4;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            TextRenderer.DrawText(e.Graphics,label,Font,ClientRectangle,
                Enabled ? ForeColor : Color.FromArgb(143,153,170),LabelFormat);
        }
    }

    bool PickKey(Keys chord)
    {
        Bind(chord);
        return hotkeyId!=0 && active==chord;
    }

    sealed class Picker : Form
    {
        readonly Func<Keys,bool> select;
        readonly CheckBox ctrl=new CheckBox {Text="Ctrl",AutoSize=true};
        readonly CheckBox alt=new CheckBox {Text="Alt",AutoSize=true};
        readonly CheckBox shift=new CheckBox {Text="Shift",AutoSize=true};
        readonly Label hint=new Label {AutoSize=true};

        public Picker(Keys current, Func<Keys,bool> select)
        {
            this.select=select;
            Text="Select key";
            StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;
            MinimizeBox=false;
            ShowInTaskbar=false;
            AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(720,255);
            hint.Text="Click a key or press it on your keyboard or mouse. Esc closes this window.";
            hint.Location=new Point(12,12);
            ctrl.Location=new Point(12,34);
            alt.Location=new Point(65,34);
            shift.Location=new Point(110,34);
            ctrl.Checked=(current&Keys.Control)!=0;
            alt.Checked=(current&Keys.Alt)!=0;
            shift.Checked=(current&Keys.Shift)!=0;
            var cancel=new ModernButton {Text="Cancel",Location=new Point(633,12),Size=new Size(75,28)};
            cancel.Click+=delegate { Close(); };
            Controls.AddRange(new Control[]{hint,ctrl,alt,shift,cancel});
            Add(12,63,"Esc:Escape:35");
            Add(65,63,"F1:F1:34 F2:F2:34 F3:F3:34 F4:F4:34");
            Add(218,63,"F5:F5:34 F6:F6:34 F7:F7:34 F8:F8:34");
            Add(371,63,"F9:F9:34 F10:F10:34 F11:F11:34 F12:F12:34");
            Add(12,101,"~:Oemtilde 1:D1 2:D2 3:D3 4:D4 5:D5 6:D6 7:D7 8:D8 9:D9 0:D0 -:OemMinus =:Oemplus Back:Back:52");
            Add(12,131,"Tab:Tab:44 Q W E R T Y U I O P [:OemOpenBrackets ]:OemCloseBrackets \\:OemPipe:38");
            Add(12,161,"Caps:CapsLock:52 A S D F G H J K L ;:OemSemicolon ':OemQuotes Enter:Enter:66");
            Add(65,191,"Z X C V B N M ,:Oemcomma .:OemPeriod /:OemQuestion");
            Add(105,221,"Space:Space:220");
            Add(470,101,"Prt:PrintScreen:34 Scr:Scroll:34 Pause:Pause:43");
            Add(470,131,"Ins:Insert:30 Home:Home:42 PgUp:PageUp:42");
            Add(470,161,"Del:Delete:30 End:End:42 PgDn:PageDown:42");
            Add(500,191,"↑:Up");
            Add(470,221,"←:Left ↓:Down →:Right");
            Add(588,101,"NL:NumLock /:Divide *:Multiply -:Subtract");
            Add(588,131,"7:NumPad7 8:NumPad8 9:NumPad9 +:Add:28:57");
            Add(588,161,"4:NumPad4 5:NumPad5 6:NumPad6");
            Add(588,191,"1:NumPad1 2:NumPad2 3:NumPad3 Ent:Enter:28:57");
            Add(588,221,"0:NumPad0:58 .:Decimal");
            Darken(this);
            foreach(Control child in Controls)
                if(child.Tag is Keys && (Keys)child.Tag==(current&Keys.KeyCode))
                    child.BackColor=Color.FromArgb(38,88,135);
        }

        void Add(int x,int y,string row)
        {
            foreach(string spec in row.Split(' '))
            {
                string[] parts=spec.Split(':');
                Keys key=(Keys)Enum.Parse(typeof(Keys),parts.Length>1 ? parts[1] : parts[0]);
                int width=parts.Length>2 ? int.Parse(parts[2]) : 28;
                int height=parts.Length>3 ? int.Parse(parts[3]) : 27;
                var keycap=new KeyCap(parts[0]) {Tag=key,Location=new Point(x,y),Size=new Size(width,height),TabStop=false,
                    Margin=Padding.Empty,Enabled=key!=Keys.F12};
                keycap.Click+=delegate {
                    Keys chord=key;
                    if(ctrl.Checked) chord|=Keys.Control;
                    if(alt.Checked) chord|=Keys.Alt;
                    if(shift.Checked) chord|=Keys.Shift;
                    Pick(chord);
                };
                Controls.Add(keycap);
                x+=width+2;
            }
        }

        public void Pick(Keys chord)
        {
            if(select(chord)) Close();
            else hint.Text="That key is unavailable. Choose another key.";
        }

        protected override bool ProcessCmdKey(ref Message message,Keys chord)
        {
            if(chord==Keys.Escape)
            {
                Close();
                return true;
            }
            var key=chord&Keys.KeyCode;
            if(key!=Keys.ControlKey && key!=Keys.ShiftKey && key!=Keys.Menu &&
               key!=Keys.LWin && key!=Keys.RWin) Pick(chord);
            return true;
        }
    }

    string HotkeyText()
    {
        return hotkeyId==0 ? "No hotkey active" : new KeysConverter().ConvertToInvariantString(active);
    }

    void Bind(Keys chord)
    {
        Keys key=chord & Keys.KeyCode;
        if(key==Keys.None || key==Keys.F12)
        {
            status.Text="Choose another key. Windows reserves F12. Active: "+HotkeyText();
            return;
        }
        if(hotkeyId!=0 && active==chord)
        {
            status.Text="Active: "+HotkeyText();
            return;
        }
        uint modifiers=0x4000;
        if((chord&Keys.Alt)!=0) modifiers|=1;
        if((chord&Keys.Control)!=0) modifiers|=2;
        if((chord&Keys.Shift)!=0) modifiers|=4;
        int next=hotkeyId==1 ? 2 : 1;
        if(!RegisterHotKey(Handle,next,modifiers,(uint)key))
        {
            status.Text="That shortcut is unavailable. Active: "+HotkeyText();
            return;
        }
        if(hotkeyId!=0) UnregisterHotKey(Handle,hotkeyId);
        hotkeyId=next;
        active=chord;
        status.Text="Active: "+HotkeyText();
        Save();
    }

    void Save()
    {
        if(hotkeyId==0) return;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(settings));
            File.WriteAllLines(settings,new[]{((int)active).ToString(),strength.Value.ToString()});
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }

    void UpdateNumber() { number.Text=(strength.Value/100.0).ToString("0.00"); }

    void HideToTray()
    {
        Save();
        Hide();
    }

    void Toggle()
    {
        preview.Stop();
        if(normal!=null)
        {
            Restore();
            return;
        }
        IntPtr dc=GetDC(IntPtr.Zero);
        try
        {
            var original=new ushort[768];
            if(dc==IntPtr.Zero || !GetDeviceGammaRamp(dc,original))
            {
                status.Text="Windows could not read display gamma.";
                return;
            }
            normal=original;
        }
        finally { if(dc!=IntPtr.Zero) ReleaseDC(IntPtr.Zero,dc); }
        ApplyNight();
    }

    void ApplyNight()
    {
        var ramp=new ushort[768];
        for(int channel=0;channel<3;channel++)
        {
            int offset=channel*256;
            for(int i=0;i<256;i++)
            {
                double source=255*Math.Pow(i/255.0,100.0/strength.Value);
                int low=Math.Min((int)source,255);
                int high=Math.Min(low+1,255);
                ramp[offset+i]=(ushort)Math.Round(normal[offset+low]+
                    (normal[offset+high]-normal[offset+low])*(source-low));
            }
        }
        IntPtr dc=GetDC(IntPtr.Zero);
        try
        {
            if(dc==IntPtr.Zero || !SetDeviceGammaRamp(dc,ramp))
            {
                status.Text="Windows rejected this gamma setting. Active: "+HotkeyText();
                return;
            }
            var applied=new ushort[768];
            bool unchanged=GetDeviceGammaRamp(dc,applied) &&
                Array.TrueForAll(new[]{32,64,96,128},i=>Math.Abs(applied[i]-normal[i])<256);
            status.Text=(unchanged ? "Driver reports no visible gamma change." : "Night gamma active at "+number.Text+".")+
                " Hotkey: "+HotkeyText();
            modeSwitch.Night=!unchanged;
            modeSwitch.Invalidate();
        }
        finally { if(dc!=IntPtr.Zero) ReleaseDC(IntPtr.Zero,dc); }
    }

    bool Restore()
    {
        IntPtr dc=GetDC(IntPtr.Zero);
        try {
            if(dc==IntPtr.Zero || !SetDeviceGammaRamp(dc,normal))
            {
                status.Text="Windows could not restore day gamma.";
                return false;
            }
            normal=null;
            modeSwitch.Night=false;
            modeSwitch.Invalidate();
            status.Text="Day gamma restored. Hotkey: "+HotkeyText();
            return true;
        } finally { if(dc!=IntPtr.Zero) ReleaseDC(IntPtr.Zero,dc); }
    }

    protected override void WndProc(ref Message message)
    {
        if(message.Msg==0x0312 && hotkeyId!=0 && message.WParam.ToInt32()==hotkeyId)
        {
            if(picker!=null) picker.Pick(active);
            else Toggle();
        }
        base.WndProc(ref message);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if(!exiting && e.CloseReason==CloseReason.UserClosing)
        {
            e.Cancel=true;
            HideToTray();
            return;
        }
        preview.Stop();
        if(normal!=null && !Restore() && e.CloseReason==CloseReason.UserClosing)
        {
            exiting=false;
            e.Cancel=true;
            Show();
            WindowState=FormWindowState.Normal;
            return;
        }
        Save();
        if(hotkeyId!=0) UnregisterHotKey(Handle,hotkeyId);
        tray.Dispose();
        preview.Dispose();
        base.OnFormClosing(e);
    }
}

