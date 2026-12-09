using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("WallPopup")]
[assembly: System.Reflection.AssemblyDescription("Frosted wallpaper picker")]
[assembly: System.Reflection.AssemblyProduct("WallPopup")]
[assembly: System.Reflection.AssemblyCompany("ThearaGithub")]
[assembly: System.Reflection.AssemblyCopyright("MIT License, 2026 ThearaGithub")]
[assembly: System.Reflection.AssemblyVersion("1.0.6.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.6.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.0.6")]
[assembly: System.Runtime.InteropServices.ComVisible(false)]

namespace WallPopup
{
    internal sealed class Item
    {
        public string Path;
        public string Name;
        public string Key;
        public Bitmap Thumb;
        public bool Failed;
    }

    internal static class Shot
    {
        private static readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
        private static Rectangle _rect;
        private static Bitmap _bmp;

        public static void Start(Rectangle r)
        {
            _rect = r;
            Thread t = new Thread(Run);
            t.IsBackground = true;
            t.Start();
        }

        private static void Run()
        {
            try
            {
                _bmp = WallForm.CaptureBackdrop(_rect);
            }
            catch
            {
            }
            Done.Set();
        }

        public static Bitmap Peek()
        {
            return Done.IsSet ? _bmp : null;
        }

        public static Bitmap Take(int ms)
        {
            Done.Wait(ms);
            return _bmp;
        }
    }

    internal static class Txt
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct LOGFONT
        {
            public int Height;
            public int Width;
            public int Escapement;
            public int Orientation;
            public int Weight;
            public byte Italic;
            public byte Underline;
            public byte StrikeOut;
            public byte CharSetBits;
            public byte OutPrecision;
            public byte ClipPrecision;
            public byte Quality;
            public byte PitchAndFamily;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string Face;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE
        {
            public int Cx;
            public int Cy;
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFontIndirectW(ref LOGFONT lf);
        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool TextOutW(IntPtr hdc, int x, int y, string s, int n);
        [DllImport("gdi32.dll")]
        private static extern int SetTextColor(IntPtr hdc, int color);
        [DllImport("gdi32.dll")]
        private static extern int SetBkMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetTextExtentPoint32W(IntPtr hdc, string s, int n, out SIZE size);

        private static IntPtr _bold;
        private static IntPtr _plain;

        private static IntPtr Handle(bool bold)
        {
            IntPtr cached = bold ? _bold : _plain;
            if (cached != IntPtr.Zero)
            {
                return cached;
            }
            LOGFONT lf = new LOGFONT();
            lf.Height = bold ? -20 : -14;
            lf.Weight = bold ? 700 : 400;
            lf.CharSetBits = 1;
            lf.Quality = 5;
            lf.PitchAndFamily = 0;
            lf.Face = "Segoe UI";
            IntPtr h = CreateFontIndirectW(ref lf);
            if (bold)
            {
                _bold = h;
            }
            else
            {
                _plain = h;
            }
            return h;
        }

        private static int Rgb(Color c)
        {
            return c.R | (c.G << 8) | (c.B << 16);
        }

        public static void Draw(Graphics g, string s, bool bold, Color c, int x, int y)
        {
            if (s == null || s.Length == 0)
            {
                return;
            }
            IntPtr hdc = g.GetHdc();
            try
            {
                IntPtr font = Handle(bold);
                IntPtr old = SelectObject(hdc, font);
                SetBkMode(hdc, 1);
                SetTextColor(hdc, Rgb(c));
                TextOutW(hdc, x, y, s, s.Length);
                SelectObject(hdc, old);
            }
            finally
            {
                g.ReleaseHdc(hdc);
            }
        }

        public static Size Measure(Graphics g, string s, bool bold)
        {
            SIZE sz;
            IntPtr hdc = g.GetHdc();
            try
            {
                IntPtr font = Handle(bold);
                IntPtr old = SelectObject(hdc, font);
                GetTextExtentPoint32W(hdc, s, s.Length, out sz);
                SelectObject(hdc, old);
            }
            finally
            {
                g.ReleaseHdc(hdc);
            }
            return new Size(sz.Cx, sz.Cy);
        }
    }
    internal sealed class Zoom : Form
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE
        {
            public int W;
            public int H;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION
        {
            public byte Op;
            public byte Flags;
            public byte Alpha;
            public byte Format;
        }

        [DllImport("user32.dll")]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dst, ref POINT dstPt, ref SIZE size, IntPtr src, ref POINT srcPt, int key, ref BLENDFUNCTION blend, int flags);
        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, int flags);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr obj);

        private const int ZoomMs = 330;
        private const int FadeMs = 210;
        private const int WsExLayered = 0x00080000;
        private const int WsExNoActivate = 0x08000000;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExTransparent = 0x00000020;

        private readonly Bitmap _img;
        private readonly Rectangle _from;
        private readonly Rectangle _to;
        private Bitmap _canvas;
        private System.Windows.Forms.Timer _timer;
        private int _elapsed;
        private bool _fading;
        private bool _covered;

        public Action Covered;
        public Action Finished;

        public Zoom(Bitmap img, Rectangle from, Rectangle to)
        {
            _img = img;
            _from = from;
            _to = to;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = to;
            ShowInTaskbar = false;
            TopMost = false;
            BackColor = Color.Black;
            DoubleBuffered = true;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WsExLayered | WsExNoActivate | WsExToolWindow | WsExTransparent;
                return cp;
            }
        }

        public void Run()
        {
            _canvas = new Bitmap(_to.Width, _to.Height, PixelFormat.Format32bppPArgb);
            PaintFrame(0);
            Show();
            // Sit at the bottom of the z-order: above the wallpaper, below normal windows.
            SetWindowPos(Handle, (IntPtr)1, _to.X, _to.Y, _to.Width, _to.Height, 0x0001 | 0x0002 | 0x0010);
            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 15;
            _timer.Tick += Tick;
            _timer.Start();
        }

        private static double Ease(double t)
        {
            double u = 1.0 - t;
            return 1.0 - u * u * u;
        }

        private void Tick(object sender, EventArgs e)
        {
            _elapsed += 15;
            if (!_fading)
            {
                double t = _elapsed / (double)ZoomMs;
                if (t > 1.0)
                {
                    t = 1.0;
                }
                PaintFrame(Ease(t));
                if (t >= 1.0)
                {
                    _fading = true;
                    _elapsed = 0;
                    if (!_covered)
                    {
                        _covered = true;
                        if (Covered != null)
                        {
                            Covered();
                        }
                    }
                    Push(255);
                }
                return;
            }
            double f = _elapsed / (double)FadeMs;
            if (f > 1.0)
            {
                f = 1.0;
            }
            Push((int)(255.0 * (1.0 - f)));
            if (f >= 1.0)
            {
                _timer.Stop();
                Close();
            }
        }

        private void PaintFrame(double k)
        {
            int x = (int)Math.Round(_from.X + (_to.X - _from.X) * k);
            int y = (int)Math.Round(_from.Y + (_to.Y - _from.Y) * k);
            int w = (int)Math.Round(_from.Width + (_to.Width - _from.Width) * k);
            int h = (int)Math.Round(_from.Height + (_to.Height - _from.Height) * k);
            Rectangle r = new Rectangle(x - _to.X, y - _to.Y, w, h);
            using (Graphics g = Graphics.FromImage(_canvas))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(_img, r);
            }
            Push(255);
        }

        private void Push(int alpha)
        {
            if (alpha < 0)
            {
                alpha = 0;
            }
            IntPtr screen = GetDC(IntPtr.Zero);
            IntPtr mem = CreateCompatibleDC(screen);
            IntPtr hbmp = _canvas.GetHbitmap(Color.FromArgb(0));
            IntPtr old = SelectObject(mem, hbmp);
            POINT dst = new POINT();
            dst.X = _to.X;
            dst.Y = _to.Y;
            SIZE size = new SIZE();
            size.W = _to.Width;
            size.H = _to.Height;
            POINT src = new POINT();
            BLENDFUNCTION blend = new BLENDFUNCTION();
            blend.Op = 0;
            blend.Flags = 0;
            blend.Alpha = (byte)alpha;
            blend.Format = 1;
            UpdateLayeredWindow(Handle, screen, ref dst, ref size, mem, ref src, 0, ref blend, 2);
            SelectObject(mem, old);
            DeleteObject(hbmp);
            DeleteDC(mem);
            ReleaseDC(IntPtr.Zero, screen);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_timer != null)
            {
                _timer.Stop();
                _timer.Dispose();
                _timer = null;
            }
            if (_canvas != null)
            {
                _canvas.Dispose();
                _canvas = null;
            }
            if (_img != null)
            {
                _img.Dispose();
            }
            base.OnFormClosed(e);
            if (Finished != null)
            {
                Finished();
            }
        }
    }

    internal sealed class WallForm : Form
    {
        private const int Pad = 20;
        private const int HeaderH = 68;
        private const int CellW = 318;
        private const int CellH = 214;
        private const int ThumbW = 300;
        private const int ThumbH = 169;

        private static readonly int Cols = Columns();

        private static int Columns()
        {
            int n = (Screen.PrimaryScreen.WorkingArea.Width - Pad * 2) / CellW;
            if (n > 5)
            {
                n = 5;
            }
            if (n < 1)
            {
                n = 1;
            }
            return n;
        }

        private readonly List<Item> _all = new List<Item>();
        private readonly List<Item> _view = new List<Item>();
        private int _sel;
        private int _offset;
        private string _filter = "";
        private string _current;
        private string _cacheDir;
        private Bitmap _bg;
        private System.Windows.Forms.Timer _poll;
        private System.Windows.Forms.Timer _anim;
        private int _animKind;
        private int _animT;
        private int _animDur;
        private int _animStart;
        private int _baseTop;
        private int _slide;
        private int _wheelAcc;
        private bool _applying;
        private Zoom _zoom;
        private bool _closing;
        private bool _ready;

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern int SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        public WallForm()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            BackColor = Color.FromArgb(18, 18, 26);
            int w = Pad * 2 + Cols * CellW;
            int h = HeaderH + CellH + 44;
            ClientSize = new Size(w, h);
            StartPosition = FormStartPosition.Manual;
            Bounds = ComputeBounds();
            _baseTop = Bounds.Top;
            Opacity = 0.55;
            Top = _baseTop + 12;
            _bg = Shot.Peek();

            _cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WallPopup", "thumbs", ThumbW.ToString() + "x" + ThumbH.ToString());
            Directory.CreateDirectory(_cacheDir);

            LoadWallpapers();
            Filter();
            ReadCurrent();
            StartThumbs();
        }

        private void LoadWallpapers()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Wallpapers");
            if (!Directory.Exists(dir))
            {
                return;
            }
            string[] files = Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories);
            for (int i = 0; i < files.Length; i++)
            {
                string ext = Path.GetExtension(files[i]).ToLowerInvariant();
                if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".bmp" && ext != ".gif")
                {
                    continue;
                }
                Item it = new Item();
                it.Path = files[i];
                it.Name = Path.GetFileNameWithoutExtension(files[i]);
                try
                {
                    it.Key = KeyFor(files[i]);
                }
                catch
                {
                    continue;
                }
                _all.Add(it);
            }
        }

        private static string KeyFor(string path)
        {
            string src = path.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(path).Ticks.ToString();
            using (MD5 md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(src));
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        private void Filter()
        {
            _view.Clear();
            string f = _filter.Trim().ToLowerInvariant();
            for (int i = 0; i < _all.Count; i++)
            {
                if (f.Length == 0 || _all[i].Name.ToLowerInvariant().Contains(f))
                {
                    _view.Add(_all[i]);
                }
            }
            _view.Sort(delegate(Item a, Item b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            if (_sel >= _view.Count)
            {
                _sel = _view.Count - 1;
            }
            if (_sel < 0)
            {
                _sel = 0;
            }
            EnsureVisible();
            Invalidate();
        }

        private void ReadCurrent()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey("Control Panel\\Desktop"))
                {
                    if (k != null)
                    {
                        _current = k.GetValue("Wallpaper") as string;
                    }
                }
            }
            catch
            {
            }
        }

        private void StartThumbs()
        {
            Thread t = new Thread(ThumbWorker);
            t.IsBackground = true;
            t.Start();
        }

        private void ThumbWorker()
        {
            for (int i = 0; i < _all.Count; i++)
            {
                Item it = _all[i];
                string file = Path.Combine(_cacheDir, it.Key + ".jpg");
                Bitmap bmp = null;

                try
                {
                    if (File.Exists(file))
                    {
                        using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        using (Image img = Image.FromStream(fs))
                        {
                            bmp = new Bitmap(img);
                        }
                    }
                }
                catch
                {
                    bmp = null;
                }

                if (bmp == null)
                {
                    try
                    {
                        using (Image src = Image.FromFile(it.Path))
                        using (Image th = src.GetThumbnailImage(ThumbW, ThumbH, null, IntPtr.Zero))
                        {
                            bmp = new Bitmap(th);
                        }
                        SaveThumb(bmp, file);
                    }
                    catch
                    {
                        it.Failed = true;
                        bmp = null;
                    }
                }

                it.Thumb = bmp;
                RefreshSafe();
            }
        }

        private static void SaveThumb(Bitmap bmp, string file)
        {
            try
            {
                string tmp = file + ".tmp";
                bmp.Save(tmp, ImageFormat.Jpeg);
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
                File.Move(tmp, file);
            }
            catch
            {
            }
        }

        private void RefreshSafe()
        {
            if (IsDisposed)
            {
                return;
            }
            try
            {
                BeginInvoke(new MethodInvoker(Invalidate));
            }
            catch
            {
            }
        }

        private void Apply(Item it)
        {
            if (_applying)
            {
                return;
            }
            _applying = true;
            Bitmap full = Cover(it.Path);
            if (full == null)
            {
                SetWallpaper(it);
                BeginClose();
                return;
            }
            Rectangle cell = CellRect(_sel);
            Rectangle from = new Rectangle(PointToScreen(new Point(cell.X, cell.Y)), new Size(ThumbW, ThumbH));
            _zoom = new Zoom(full, from, Screen.PrimaryScreen.Bounds);
            _zoom.Covered = delegate
            {
                SetWallpaper(it);
                Hide();
            };
            _zoom.Finished = delegate { Close(); };
            // Step out of the way; the zoom plays underneath normal windows.
            Hide();
            _zoom.Run();
        }

        private void SetWallpaper(Item it)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey("Control Panel\\Desktop", true))
                {
                    if (k != null)
                    {
                        k.SetValue("WallpaperStyle", "10");
                        k.SetValue("TileWallpaper", "0");
                    }
                }
            }
            catch
            {
            }
            SystemParametersInfo(0x0014, 0, it.Path, 0x01 | 0x02);
        }

        private static Bitmap Cover(string path)
        {
            try
            {
                Rectangle scr = Screen.PrimaryScreen.Bounds;
                int w = scr.Width;
                int h = scr.Height;
                using (Image src = Image.FromFile(path))
                {
                    Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        double s = Math.Max(w / (double)src.Width, h / (double)src.Height);
                        int dw = (int)Math.Ceiling(src.Width * s);
                        int dh = (int)Math.Ceiling(src.Height * s);
                        g.DrawImage(src, new Rectangle((w - dw) / 2, (h - dh) / 2, dw, dh));
                    }
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }

        internal static Rectangle ComputeBounds()
        {
            int w = Pad * 2 + Cols * CellW;
            int h = HeaderH + CellH + 44;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            w = Math.Min(w, wa.Width);
            h = Math.Min(h, wa.Height);
            return new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);
        }

        internal static Bitmap CaptureBackdrop(Rectangle r)
        {
            Bitmap small = null;
            try
            {
                Rectangle screen = Screen.PrimaryScreen.Bounds;
                Rectangle src = Rectangle.Intersect(r, screen);
                if (src.Width < 2 || src.Height < 2)
                {
                    return null;
                }
                int mw = Math.Max(1, r.Width / 3);
                int mh = Math.Max(1, r.Height / 3);
                int sw = Math.Max(1, mw / 3);
                int sh = Math.Max(1, mh / 3);
                using (Bitmap full = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(full))
                    {
                        g.CopyFromScreen(r.X, r.Y, 0, 0, r.Size, CopyPixelOperation.SourceCopy);
                    }
                    using (Bitmap mid = new Bitmap(mw, mh, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics g = Graphics.FromImage(mid))
                        {
                            g.InterpolationMode = InterpolationMode.Bilinear;
                            g.DrawImage(full, new Rectangle(0, 0, mw, mh));
                        }
                        small = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
                        using (Graphics g = Graphics.FromImage(small))
                        {
                            g.InterpolationMode = InterpolationMode.Bilinear;
                            g.DrawImage(mid, new Rectangle(0, 0, sw, sh));
                        }
                    }
                }
                Bitmap blur = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(blur))
                {
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.DrawImage(small, new Rectangle(0, 0, r.Width, r.Height));
                }
                small.Dispose();
                return blur;
            }
            catch
            {
                if (small != null) { small.Dispose(); }
                return null;
            }
        }

        private void SelectCurrent()
        {
            if (_current == null)
            {
                return;
            }
            for (int i = 0; i < _view.Count; i++)
            {
                if (string.Equals(_view[i].Path, _current, StringComparison.OrdinalIgnoreCase))
                {
                    _sel = i;
                    EnsureVisible();
                    Invalidate();
                    return;
                }
            }
        }

        private Rectangle CellRect(int k)
        {
            int col = k - _offset;
            return new Rectangle(Pad + col * CellW, HeaderH, CellW - 8, CellH - 8);
        }

        private void ClampOffset()
        {
            int max = _view.Count - Cols;
            if (max < 0)
            {
                max = 0;
            }
            if (_offset > max)
            {
                _offset = max;
            }
            if (_offset < 0)
            {
                _offset = 0;
            }
        }

        private void EnsureVisible()
        {
            if (_view.Count == 0)
            {
                _offset = 0;
                return;
            }
            if (_sel < _offset)
            {
                _offset = _sel;
            }
            else if (_sel >= _offset + Cols)
            {
                _offset = _sel - Cols + 1;
            }
            ClampOffset();
        }

        private int HitTest(Point p)
        {
            for (int k = _offset; k < _view.Count && k < _offset + Cols; k++)
            {
                if (CellRect(k).Contains(p))
                {
                    return k;
                }
            }
            return -1;
        }

        private void MoveSel(int delta)
        {
            if (_view.Count == 0)
            {
                return;
            }
            int n = _sel + delta;
            if (n < 0)
            {
                n = 0;
            }
            if (n >= _view.Count)
            {
                n = _view.Count - 1;
            }
            int before = _offset;
            _sel = n;
            EnsureVisible();
            int after = _offset;
            if (_ready && after != before && _slide == 0)
            {
                _slide = (after > before ? 1 : -1) * CellW;
                StartAnim(3, 130, _slide);
                return;
            }
            Invalidate();
        }
        private void StartAnim(int kind, int dur, int start)
        {
            _animKind = kind;
            _animT = 0;
            _animDur = dur;
            _animStart = start;
            if (_anim == null)
            {
                _anim = new System.Windows.Forms.Timer();
                _anim.Interval = 15;
                _anim.Tick += AnimTick;
            }
            _anim.Start();
        }

        private void StopAnim()
        {
            if (_anim != null)
            {
                _anim.Stop();
            }
            _animKind = 0;
        }

        private void AnimTick(object sender, EventArgs e)
        {
            _animT += 15;
            double p = _animDur <= 0 ? 1.0 : (double)_animT / (double)_animDur;
            if (p > 1.0)
            {
                p = 1.0;
            }
            if (_animKind == 1)
            {
                double inEase = 1.0 - Math.Pow(1.0 - p, 3.0);
                Opacity = 0.55 + 0.45 * inEase;
                Top = _baseTop + (int)Math.Round((1.0 - inEase) * 12.0);
                if (p >= 1.0)
                {
                    Opacity = 1.0;
                    Top = _baseTop;
                    StopAnim();
                }
            }
            else if (_animKind == 2)
            {
                Opacity = 1.0 - p;
                Top = _baseTop + (int)Math.Round(p * 10.0);
                if (p >= 1.0)
                {
                    StopAnim();
                    Close();
                }
            }
            else if (_animKind == 3)
            {
                double ease = 1.0 - Math.Pow(1.0 - p, 3.0);
                _slide = (int)Math.Round((double)_animStart * (1.0 - ease));
                if (p >= 1.0)
                {
                    _slide = 0;
                    StopAnim();
                }
                Invalidate();
            }
        }

        private void BeginClose()
        {
            if (_closing)
            {
                return;
            }
            _closing = true;
            StartAnim(2, 110, 0);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_bg == null)
            {
                _poll = new System.Windows.Forms.Timer();
                _poll.Interval = 15;
                _poll.Tick += delegate
                {
                    Bitmap b = Shot.Peek();
                    if (b == null)
                    {
                        return;
                    }
                    _bg = b;
                    _poll.Stop();
                    _poll.Dispose();
                    _poll = null;
                    Invalidate();
                };
                _poll.Start();
            }
            try
            {
                int round = 2;
                DwmSetWindowAttribute(Handle, 33, ref round, 4);
            }
            catch
            {
            }
            SelectCurrent();
            Activate();
            _ready = true;
            StartAnim(1, 150, 0);
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_poll != null) { _poll.Stop(); _poll.Dispose(); _poll = null; }
            if (_anim != null) { _anim.Stop(); _anim.Dispose(); _anim = null; }
            if (_bg != null) { _bg.Dispose(); _bg = null; }
            base.OnFormClosed(e);
        }


        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (_applying)
            {
                return;
            }
            if (_ready)
            {
                BeginClose();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_applying)
            {
                return;
            }
            if (e.KeyCode == Keys.Escape)
            {
                BeginClose();
                return;
            }
            if (e.KeyCode == Keys.Enter)
            {
                if (_sel >= 0 && _sel < _view.Count)
                {
                    Apply(_view[_sel]);
                }
                return;
            }
            if (e.KeyCode == Keys.Left) { MoveSel(-1); e.Handled = true; return; }
            if (e.KeyCode == Keys.Right) { MoveSel(1); e.Handled = true; return; }
            if (e.KeyCode == Keys.Up) { MoveSel(-1); e.Handled = true; return; }
            if (e.KeyCode == Keys.Down) { MoveSel(1); e.Handled = true; return; }
            if (e.KeyCode == Keys.PageUp) { MoveSel(-Cols); e.Handled = true; return; }
            if (e.KeyCode == Keys.PageDown) { MoveSel(Cols); e.Handled = true; return; }
            if (e.KeyCode == Keys.Home) { _sel = 0; Invalidate(); e.Handled = true; return; }
            if (e.KeyCode == Keys.End) { _sel = _view.Count - 1; Invalidate(); e.Handled = true; return; }
            if (e.KeyCode == Keys.Back)
            {
                if (_filter.Length > 0)
                {
                    _filter = _filter.Substring(0, _filter.Length - 1);
                    Filter();
                }
                e.Handled = true;
                return;
            }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            char c = e.KeyChar;
            if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_')
            {
                _filter += c.ToString();
                Filter();
                e.Handled = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = HitTest(e.Location);
            if (i >= 0 && i != _sel)
            {
                _sel = i;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int i = HitTest(e.Location);
            if (i >= 0)
            {
                _sel = i;
                Apply(_view[i]);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            bool horiz = (ModifierKeys & Keys.Shift) == Keys.Shift;
            if (horiz)
            {
                ScrollBy(e.Delta);
            }
            else
            {
                MoveSel(e.Delta > 0 ? -1 : 1);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x020E)
            {
                int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                if (delta != 0)
                {
                    ScrollBy(delta);
                }
                return;
            }
            base.WndProc(ref m);
        }

        private void ScrollBy(int delta)
        {
            if (_slide != 0)
            {
                return;
            }
            _wheelAcc += delta;
            while (_wheelAcc >= 120)
            {
                _wheelAcc -= 120;
                MoveSel(1);
            }
            while (_wheelAcc <= -120)
            {
                _wheelAcc += 120;
                MoveSel(-1);
            }
        }

        private static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            if (_bg != null)
            {
                g.DrawImage(_bg, ClientRectangle);
            }
            using (SolidBrush tint = new SolidBrush(Color.FromArgb(142, 16, 16, 26)))
            {
                g.FillRectangle(tint, ClientRectangle);
            }
            using (Pen edge = new Pen(Color.FromArgb(45, 255, 255, 255)))
            {
                g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
            }

            Color white = Color.FromArgb(235, 240, 245);
            Color dim = Color.FromArgb(150, 160, 180);
            using (SolidBrush cellBg = new SolidBrush(Color.FromArgb(70, 30, 32, 44)))
            {
                Txt.Draw(g, "Wallpapers", true, white, Pad, 13);

                string search = _filter.Length == 0 ? "type to filter" : _filter;
                Txt.Draw(g, search, false, _filter.Length == 0 ? dim : white, Pad + 175, 24);

                int here = _view.Count == 0 ? 0 : _sel + 1;
                string right = here.ToString() + " / " + _view.Count.ToString() + " items";
                Size rs = Txt.Measure(g, right, false);
                Txt.Draw(g, right, false, dim, Width - Pad - rs.Width, 23);

                GraphicsState gridState = g.Save();
                g.SetClip(new Rectangle(0, HeaderH - 8, Width, CellH + 16));
                g.TranslateTransform(_slide, 0);
                for (int idx = _offset; idx < _view.Count && idx < _offset + Cols; idx++)
                {
                    Item it = _view[idx];
                    Rectangle cell = CellRect(idx);
                    Rectangle thumb = new Rectangle(cell.X, cell.Y, ThumbW, ThumbH);
                    bool sel = idx == _sel;

                    using (GraphicsPath path = RoundRect(thumb, 10))
                    {
                        g.FillPath(cellBg, path);
                        if (it.Thumb != null)
                        {
                            GraphicsState st = g.Save();
                            g.SetClip(path);
                            g.DrawImage(it.Thumb, thumb);
                            g.Restore(st);
                        }
                        else
                        {
                            string msg = it.Failed ? "unsupported" : "loading";
                            Size ms = Txt.Measure(g, msg, false);
                            Txt.Draw(g, msg, false, dim, thumb.X + (thumb.Width - ms.Width) / 2, thumb.Y + (thumb.Height - ms.Height) / 2);
                        }
                        if (sel)
                        {
                            Rectangle glowRect = thumb;
                            glowRect.Inflate(4, 4);
                            using (GraphicsPath glowPath = RoundRect(glowRect, 13))
                            using (Pen glow = new Pen(Color.FromArgb(70, 10, 132, 255), 3f))
                            {
                                g.DrawPath(glow, glowPath);
                            }
                            using (Pen accent = new Pen(Color.FromArgb(10, 132, 255), 2f))
                            {
                                g.DrawPath(accent, path);
                            }
                        }
                    }

                    bool isCurrent = _current != null && string.Equals(_current, it.Path, StringComparison.OrdinalIgnoreCase);
                    string label = it.Name;
                    int limit = isCurrent ? 24 : 32;
                    if (label.Length > limit)
                    {
                        label = label.Substring(0, limit - 1) + "...";
                    }
                    Txt.Draw(g, label, false, sel ? white : dim, cell.X, thumb.Bottom + 6);

                    if (isCurrent)
                    {
                        Size cs = Txt.Measure(g, "current", false);
                        Txt.Draw(g, "current", false, dim, cell.X + ThumbW - cs.Width, thumb.Bottom + 6);
                    }
                }

                g.Restore(gridState);

                if (_view.Count == 0)
                {
                    Txt.Draw(g, "No images in Pictures\\Wallpapers", false, dim, Pad, HeaderH + 40);
                }

                string hint = "arrows move    enter apply    esc close";
                Txt.Draw(g, hint, false, dim, Pad, Height - 30);
            }
        }
    }

    internal static class Entry
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }
            Shot.Start(WallForm.ComputeBounds());
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                WallForm wf = new WallForm();
                Application.Run(wf);
            }
            catch (Exception ex)
            {
                File.AppendAllText(Path.Combine(Path.GetTempPath(), "wallpopup.log"), "FATAL " + ex.ToString() + Environment.NewLine);
                throw;
            }
        }
    }
}
