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
[assembly: System.Reflection.AssemblyVersion("1.0.2.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.2.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.0.2")]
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

    internal sealed class WallForm : Form
    {
        private const int Cols = 4;
        private const int Rows = 3;
        private const int PerPage = Cols * Rows;
        private const int Pad = 20;
        private const int HeaderH = 64;
        private const int CellW = 240;
        private const int CellH = 168;
        private const int ThumbW = 220;
        private const int ThumbH = 124;

        private readonly List<Item> _all = new List<Item>();
        private readonly List<Item> _view = new List<Item>();
        private int _sel;
        private string _filter = "";
        private string _current;
        private string _cacheDir;
        private Bitmap _bg;
        private System.Windows.Forms.Timer _poll;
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
            int h = HeaderH + Rows * CellH + 44;
            ClientSize = new Size(w, h);
            StartPosition = FormStartPosition.Manual;
            Bounds = ComputeBounds();
            _bg = Shot.Peek();

            _cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WallPopup", "thumbs");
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
            Close();
        }

        internal static Rectangle ComputeBounds()
        {
            int w = Pad * 2 + Cols * CellW;
            int h = HeaderH + Rows * CellH + 44;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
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
                    Invalidate();
                    return;
                }
            }
        }

        private int PageStart()
        {
            if (_view.Count == 0)
            {
                return 0;
            }
            return (_sel / PerPage) * PerPage;
        }

        private static Rectangle CellRect(int k)
        {
            int col = k % Cols;
            int row = k / Cols;
            return new Rectangle(Pad + col * CellW, HeaderH + row * CellH, CellW - 8, CellH - 8);
        }

        private int HitTest(Point p)
        {
            int start = PageStart();
            for (int k = 0; k < PerPage; k++)
            {
                int idx = start + k;
                if (idx >= _view.Count)
                {
                    break;
                }
                if (CellRect(k).Contains(p))
                {
                    return idx;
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
            _sel = n;
            Invalidate();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_poll != null) { _poll.Stop(); _poll.Dispose(); _poll = null; }
            if (_bg != null) { _bg.Dispose(); _bg = null; }
            base.OnFormClosed(e);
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
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (_ready)
            {
                Close();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                Close();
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
            if (e.KeyCode == Keys.Up) { MoveSel(-Cols); e.Handled = true; return; }
            if (e.KeyCode == Keys.Down) { MoveSel(Cols); e.Handled = true; return; }
            if (e.KeyCode == Keys.PageUp) { MoveSel(-PerPage); e.Handled = true; return; }
            if (e.KeyCode == Keys.PageDown) { MoveSel(PerPage); e.Handled = true; return; }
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
            MoveSel(e.Delta > 0 ? -PerPage : PerPage);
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

            using (Font fTitle = new Font("Segoe UI", 12f, FontStyle.Bold))
            using (Font fSmall = new Font("Segoe UI", 9f))
            using (SolidBrush white = new SolidBrush(Color.FromArgb(235, 240, 245)))
            using (SolidBrush dim = new SolidBrush(Color.FromArgb(140, 150, 170)))
            using (SolidBrush cellBg = new SolidBrush(Color.FromArgb(70, 30, 32, 44)))
            {
                g.DrawString("Wallpapers", fTitle, white, Pad, 18);

                string search = _filter.Length == 0 ? "type to filter" : _filter;
                g.DrawString(search, fSmall, _filter.Length == 0 ? dim : white, Pad + 130, 25);

                int pages = (_view.Count + PerPage - 1) / PerPage;
                if (pages < 1)
                {
                    pages = 1;
                }
                string right = (_sel / PerPage + 1).ToString() + " / " + pages.ToString() + "    " + _view.Count.ToString() + " items";
                SizeF rs = g.MeasureString(right, fSmall);
                g.DrawString(right, fSmall, dim, Width - Pad - rs.Width, 26);

                int start = PageStart();
                for (int k = 0; k < PerPage; k++)
                {
                    int idx = start + k;
                    if (idx >= _view.Count)
                    {
                        break;
                    }
                    Item it = _view[idx];
                    Rectangle cell = CellRect(k);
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
                            SizeF ms = g.MeasureString(msg, fSmall);
                            g.DrawString(msg, fSmall, dim, thumb.X + (thumb.Width - ms.Width) / 2f, thumb.Y + (thumb.Height - ms.Height) / 2f);
                        }
                        if (sel)
                        {
                            using (Pen accent = new Pen(Color.FromArgb(10, 132, 255), 2f))
                            {
                                g.DrawPath(accent, path);
                            }
                        }
                    }

                    string label = it.Name;
                    if (label.Length > 30)
                    {
                        label = label.Substring(0, 29) + "...";
                    }
                    g.DrawString(label, fSmall, sel ? white : dim, cell.X, thumb.Bottom + 6);

                    if (_current != null && string.Equals(_current, it.Path, StringComparison.OrdinalIgnoreCase))
                    {
                        SizeF cs = g.MeasureString("current", fSmall);
                        g.DrawString("current", fSmall, dim, cell.X + ThumbW - cs.Width, thumb.Bottom + 6);
                    }
                }

                if (_view.Count == 0)
                {
                    g.DrawString("No images in Pictures\\Wallpapers", fSmall, dim, Pad, HeaderH + 40);
                }

                string hint = "arrows move    enter apply    esc close";
                g.DrawString(hint, fSmall, dim, Pad, Height - 28);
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
