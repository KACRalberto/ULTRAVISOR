using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

namespace WinFormsApp1.Core
{
    public enum SelectionTool { Rectangle, Circle, Point, Edit }

    public abstract class SelectionShape
    {
        public Color Color { get; set; }
        public bool IsSelected { get; set; } = false;

        protected SelectionShape(Color color) { Color = color; }

        public abstract Rectangle BoundingBox { get; }
        public abstract bool Contains(Point p);
        public abstract void DrawOn(Graphics g);

        // LA SOLUCIÓN AL CONGELAMIENTO: Renderiza la forma en RAM a velocidad absurda
        public virtual bool[,] GetRasterMask()
        {
            var bounds = BoundingBox;
            bool[,] mask = new bool[bounds.Height, bounds.Width];
            if (bounds.Width <= 0 || bounds.Height <= 0) return mask;

            using var bmp = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.Black);
            g.TranslateTransform(-bounds.X, -bounds.Y); // Alineamos al lienzo

            // Pintamos la forma en blanco puro
            if (this is PolygonShape ps) g.FillPolygon(Brushes.White, ps.Puntos);
            else if (this is RectShape rs) g.FillRectangle(Brushes.White, rs.Rect);
            else if (this is CircleShape cs) g.FillEllipse(Brushes.White, cs.Center.X - cs.Radius, cs.Center.Y - cs.Radius, cs.Radius * 2, cs.Radius * 2);
            else if (this is PointShape pt) g.FillRectangle(Brushes.White, pt.Point.X - 2, pt.Point.Y - 2, 4, 4);

            // Leemos la memoria RAM en bloque (LockBits), ignorando GetPixel que es lentísimo
            var bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, bmp.PixelFormat);
            int bytes = Math.Abs(bd.Stride) * bmp.Height;
            byte[] rgbValues = new byte[bytes];
            Marshal.Copy(bd.Scan0, rgbValues, 0, bytes);
            bmp.UnlockBits(bd);

            for (int y = 0; y < bounds.Height; y++)
            {
                int rowStart = y * bd.Stride;
                for (int x = 0; x < bounds.Width; x++)
                {
                    // Comprobamos si el canal Azul supera 128 (significa que es Blanco)
                    mask[y, x] = rgbValues[rowStart + (x * 4)] > 128;
                }
            }
            return mask;
        }
    }

    public class PointShape : SelectionShape
    {
        public Point Point { get; set; }
        public override Rectangle BoundingBox => new Rectangle(Point.X, Point.Y, 1, 1);
        public PointShape(Point pt, Color c) : base(c) { Point = pt; }
        public override bool Contains(Point p) => Math.Abs(p.X - Point.X) <= 2 && Math.Abs(p.Y - Point.Y) <= 2;
        public override void DrawOn(Graphics g)
        {
            using var brush = new SolidBrush(Color); g.FillRectangle(brush, Point.X - 2, Point.Y - 2, 4, 4);
        }
    }

    public class RectShape : SelectionShape
    {
        public Rectangle Rect { get; set; }
        public override Rectangle BoundingBox => Rect;
        public RectShape(Rectangle r, Color c) : base(c) { Rect = r; }
        public override bool Contains(Point p) => Rect.Contains(p);
        public override void DrawOn(Graphics g)
        {
            using var pen = new Pen(Color, 2f); g.DrawRectangle(pen, Rect);
            using var brush = new SolidBrush(Color.FromArgb(IsSelected ? 80 : 40, Color)); g.FillRectangle(brush, Rect);
        }
    }

    public class CircleShape : SelectionShape
    {
        public Point Center { get; set; }
        public int Radius { get; set; }
        public override Rectangle BoundingBox => new Rectangle(Center.X - Radius, Center.Y - Radius, Radius * 2, Radius * 2);
        public CircleShape(Point c, int r, Color color) : base(color) { Center = c; Radius = r; }
        public override bool Contains(Point p) => (p.X - Center.X) * (p.X - Center.X) + (p.Y - Center.Y) * (p.Y - Center.Y) <= Radius * Radius;
        public override void DrawOn(Graphics g)
        {
            using var pen = new Pen(Color, 2f); g.DrawEllipse(pen, Center.X - Radius, Center.Y - Radius, Radius * 2, Radius * 2);
            using var brush = new SolidBrush(Color.FromArgb(IsSelected ? 80 : 40, Color)); g.FillEllipse(brush, Center.X - Radius, Center.Y - Radius, Radius * 2, Radius * 2);
        }
    }

    public class PolygonShape : SelectionShape
    {
        public Point[] Puntos { get; set; }
        private GraphicsPath _path;

        public override Rectangle BoundingBox
        {
            get
            {
                if (Puntos == null || Puntos.Length == 0) return Rectangle.Empty;
                int minX = Puntos.Min(p => p.X), maxX = Puntos.Max(p => p.X);
                int minY = Puntos.Min(p => p.Y), maxY = Puntos.Max(p => p.Y);
                return new Rectangle(minX, minY, maxX - minX, maxY - minY);
            }
        }

        public PolygonShape(Point[] puntos, Color color) : base(color) { Puntos = puntos; ActualizarPath(); }

        public void ActualizarPath()
        {
            _path?.Dispose();
            _path = new GraphicsPath();
            if (Puntos != null && Puntos.Length >= 3) _path.AddPolygon(Puntos);
        }

        public override bool Contains(Point p) { if (_path == null) return false; return _path.IsVisible(p); }

        public int GetVertexAt(Point p, float scale)
        {
            float radioAgarre = 6f / scale;
            for (int i = 0; i < Puntos.Length; i++)
            {
                float dx = Puntos[i].X - p.X; float dy = Puntos[i].Y - p.Y;
                if ((dx * dx + dy * dy) <= (radioAgarre * radioAgarre)) return i;
            }
            return -1;
        }

        public override void DrawOn(Graphics g)
        {
            if (Puntos == null || Puntos.Length < 3) return;
            using var pen = new Pen(Color, 2f); g.DrawPolygon(pen, Puntos);
            using var brush = new SolidBrush(Color.FromArgb(IsSelected ? 80 : 40, Color)); g.FillPolygon(brush, Puntos);
            if (IsSelected)
            {
                float size = 4f / g.Transform.Elements[0];
                using var handleBrush = new SolidBrush(Color.White);
                foreach (var pt in Puntos)
                {
                    g.FillRectangle(handleBrush, pt.X - size / 2, pt.Y - size / 2, size, size);
                    g.DrawRectangle(Pens.Black, pt.X - size / 2, pt.Y - size / 2, size, size);
                }
            }
        }
    }
}