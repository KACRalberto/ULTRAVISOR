using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using WeifenLuo.WinFormsUI.Docking;
using WinFormsApp1.Core;

namespace WinFormsApp1.UI
{
    public class VisorPanel : DockContent
    {
        private PictureBox _pictureBox;
        private Label _lblInfo;
        private ProgressBar _barraProgreso;
        private TrackBar _sliderBandas;
        private Label _lblBanda;
        private ComboBox _dropModoVista;
        private HyperspectralCube _cuboActivo;

        public List<SelectionShape> Selecciones { get; private set; } = new();
        private SelectionTool _herramientaActual = SelectionTool.Rectangle;
        private bool _arrastrando = false;
        private Point _inicioArrastreImagen, _actualArrastreImagen;
        private PolygonShape _poligonoEditando = null;
        private int _indiceVerticeArrastrado = -1;

        public event EventHandler<string> ArchivoSoltado;
        public event EventHandler<SelectionShape> NuevaSeleccionRealizada;
        public event EventHandler SeleccionesBorradas;
        public event EventHandler<Point> PixelApuntado;

        public VisorPanel()
        {
            this.Text = "📺 Visor Científico 2D";
            this.BackColor = Color.Black;
            ConfigurarInterfaz();
            ConfigurarEventosRaton();
        }

        private void ConfigurarInterfaz()
        {
            _lblInfo = new Label { Text = "Arrastra un archivo .hdr para comenzar.", ForeColor = Color.DarkGray, Dock = DockStyle.Top, Height = 30, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 10, FontStyle.Bold) };

            // CORRECCIÓN: Aumentamos el Height a 75 para que los controles no desaparezcan al hacer salto de línea
            var toolBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 75, BackColor = Color.FromArgb(30, 30, 35), Padding = new Padding(5) };

            _dropModoVista = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(45, 45, 50),
                ForeColor = Color.Gold,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Width = 190,
                Margin = new Padding(10, 5, 10, 0)
            };

            _dropModoVista.Items.AddRange(new string[] { "⚪ Escala de Grises", "🌈 Color Natural (RGB)", "🌿 NDVI (Salud)", "💧 Humedad", "🔥 Térmico (Hot)", "🌊 Térmico (Jet)", "🍭 Arcoíris (Rainbow)" });
            _dropModoVista.SelectedIndex = 0;
            _dropModoVista.SelectedIndexChanged += (s, e) => RenderizarImagenAsync();

            var btnRect = new Button { Text = "⬜ Rect", FlatStyle = FlatStyle.Flat, ForeColor = Color.White, Cursor = Cursors.Hand, AutoSize = true };
            var btnCirc = new Button { Text = "⭕ Circ", FlatStyle = FlatStyle.Flat, ForeColor = Color.White, Cursor = Cursors.Hand, AutoSize = true };
            var btnEdit = new Button { Text = "👆 Editar", FlatStyle = FlatStyle.Flat, ForeColor = Color.LightSkyBlue, Cursor = Cursors.Hand, AutoSize = true };
            var btnClear = new Button { Text = "🗑️ Limpiar", FlatStyle = FlatStyle.Flat, ForeColor = Color.IndianRed, Cursor = Cursors.Hand, AutoSize = true };
            var btnExport = new Button { Text = "📸 Guardar", FlatStyle = FlatStyle.Flat, ForeColor = Color.MediumSpringGreen, Cursor = Cursors.Hand, AutoSize = true };

            btnRect.Click += (s, e) => _herramientaActual = SelectionTool.Rectangle;
            btnCirc.Click += (s, e) => _herramientaActual = SelectionTool.Circle;
            btnEdit.Click += (s, e) => _herramientaActual = SelectionTool.Edit;
            btnClear.Click += (s, e) => { Selecciones.Clear(); RenderizarImagenAsync(); SeleccionesBorradas?.Invoke(this, EventArgs.Empty); };
            btnExport.Click += (s, e) => { if (_pictureBox.Image != null) { using var sfd = new SaveFileDialog { Filter = "PNG|*.png" }; if (sfd.ShowDialog() == DialogResult.OK) _pictureBox.Image.Save(sfd.FileName, ImageFormat.Png); } };

            _lblBanda = new Label { Text = "Banda:", ForeColor = Color.White, AutoSize = true, Margin = new Padding(20, 10, 0, 0) };
            _sliderBandas = new TrackBar { Width = 250, TickStyle = TickStyle.None, Enabled = false };
            _sliderBandas.Scroll += (s, e) => RenderizarImagenAsync();

            toolBar.Controls.AddRange(new Control[] { _dropModoVista, btnRect, btnCirc, btnEdit, btnClear, btnExport, _lblBanda, _sliderBandas });

            _barraProgreso = new ProgressBar { Dock = DockStyle.Bottom, Height = 10, Visible = false, Style = ProgressBarStyle.Continuous };
            _pictureBox = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(15, 15, 15), AllowDrop = true, Cursor = Cursors.Cross };

            _pictureBox.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            _pictureBox.DragDrop += (s, e) =>
            {
                var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                var validExt = new[] { ".hdr", ".raw", ".bil", ".bip", ".img" };
                var archivo = files.FirstOrDefault(f => validExt.Contains(Path.GetExtension(f).ToLowerInvariant()));
                if (archivo != null) ArchivoSoltado?.Invoke(this, archivo);
            };

            this.Controls.AddRange(new Control[] { _pictureBox, toolBar, _lblInfo, _barraProgreso });
        }

        public void SetCubo(HyperspectralCube cubo, string nombreCamara)
        {
            _cuboActivo = cubo;
            _sliderBandas.Enabled = true;
            _sliderBandas.Maximum = cubo.Bands - 1;
            _sliderBandas.Value = cubo.Bands / 2;
            _lblInfo.Text = $"Cámara: {nombreCamara} | {cubo.Samples}x{cubo.Lines} px | {cubo.Bands} Bandas";
            _lblInfo.ForeColor = Color.LightGreen;
            RenderizarImagenAsync();
        }

        // CORRECCIÓN: Buscador exacto de longitudes de onda
        private int ObtenerBanda(double ondaObjetivo, double porcentajeSeguridad)
        {
            if (_cuboActivo.Header.Wavelengths != null && _cuboActivo.Header.Wavelengths.Count == _cuboActivo.Bands)
            {
                double minDistancia = double.MaxValue;
                int indiceMejor = 0;
                for (int i = 0; i < _cuboActivo.Bands; i++)
                {
                    double diff = Math.Abs(_cuboActivo.Header.Wavelengths[i] - ondaObjetivo);
                    if (diff < minDistancia) { minDistancia = diff; indiceMejor = i; }
                }
                return indiceMejor;
            }
            // Si el archivo no tiene Wavelengths guardadas, usamos proporciones seguras
            return (int)(_cuboActivo.Bands * porcentajeSeguridad);
        }

        public async void RenderizarImagenAsync()
        {
            if (_cuboActivo == null) return;

            int bandaActual = _sliderBandas.Value;
            string modoVista = _dropModoVista.SelectedItem.ToString();
            _lblBanda.Text = $"Banda: {bandaActual + 1}";
            _sliderBandas.Enabled = modoVista.Contains("Gris") || modoVista.Contains("Térmico") || modoVista.Contains("Arcoíris");

            Bitmap bmp = null;
            await Task.Run(() =>
            {
                if (modoVista.Contains("Color Natural"))
                {
                    // Buscamos 640nm (Rojo), 550nm (Verde), 460nm (Azul)
                    int r = ObtenerBanda(640, 0.35);
                    int g = ObtenerBanda(550, 0.20);
                    int b = ObtenerBanda(460, 0.10);
                    bmp = BliRenderer.RenderRGB(_cuboActivo, r, g, b);
                }
                else if (modoVista.Contains("NDVI"))
                {
                    int nir = ObtenerBanda(800, 0.80);
                    int red = ObtenerBanda(640, 0.35);
                    bmp = BliRenderer.RenderIndex(_cuboActivo, nir, red, "NDVI");
                }
                else if (modoVista.Contains("Humedad"))
                {
                    int b1 = ObtenerBanda(970, 0.95);
                    int b2 = ObtenerBanda(900, 0.85);
                    bmp = BliRenderer.RenderIndex(_cuboActivo, b1, b2, "Ratio");
                }
                else
                {
                    var opt = new BliRenderOptions { Colormap = BliColormap.Grayscale };
                    if (modoVista.Contains("Hot")) opt.Colormap = BliColormap.Hot;
                    if (modoVista.Contains("Jet")) opt.Colormap = BliColormap.Jet;
                    if (modoVista.Contains("Arcoíris")) opt.Colormap = BliColormap.Rainbow;
                    bmp = BliRenderer.RenderBand(_cuboActivo, bandaActual, opt);
                }
            });

            if (Selecciones.Count > 0 && bmp != null)
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    Region reg = new Region(new Rectangle(0, 0, bmp.Width, bmp.Height));
                    foreach (var roi in Selecciones)
                    {
                        GraphicsPath p = new GraphicsPath();
                        if (roi is PolygonShape ps) p.AddPolygon(ps.Puntos);
                        else if (roi is RectShape rs) p.AddRectangle(rs.Rect);
                        else if (roi is CircleShape cs) p.AddEllipse(cs.Center.X - cs.Radius, cs.Center.Y - cs.Radius, cs.Radius * 2, cs.Radius * 2);
                        reg.Exclude(p);
                    }
                    g.FillRegion(Brushes.Black, reg);
                }
            }

            _barraProgreso.Visible = false;
            if (_pictureBox.Image != null) _pictureBox.Image.Dispose();
            _pictureBox.Image = bmp;
            Repintar();
        }

        public void BorrarSeleccionada()
        {
            var aBorrar = Selecciones.FirstOrDefault(s => s.IsSelected);
            if (aBorrar != null) { Selecciones.Remove(aBorrar); _poligonoEditando = null; RenderizarImagenAsync(); SeleccionesBorradas?.Invoke(this, EventArgs.Empty); }
        }

        private void ConfigurarEventosRaton()
        {
            _pictureBox.MouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Left || _pictureBox.Image == null) return;
                var pt = TraducirCoordenadas(e.Location);
                if (pt == null) return;

                if (_herramientaActual == SelectionTool.Edit)
                {
                    float scale = Math.Min((float)_pictureBox.Width / _pictureBox.Image.Width, (float)_pictureBox.Height / _pictureBox.Image.Height);
                    if (_poligonoEditando != null) { _indiceVerticeArrastrado = _poligonoEditando.GetVertexAt(pt.Value, scale); if (_indiceVerticeArrastrado != -1) return; }

                    bool cambioSeleccion = false;
                    foreach (var roi in Selecciones)
                    {
                        bool estabaSeleccionado = roi.IsSelected;
                        roi.IsSelected = roi.Contains(pt.Value);
                        if (estabaSeleccionado != roi.IsSelected) cambioSeleccion = true;
                        if (roi.IsSelected) _poligonoEditando = roi as PolygonShape;
                    }
                    if (cambioSeleccion) Repintar();
                    return;
                }
                _arrastrando = true;
                _inicioArrastreImagen = _actualArrastreImagen = pt.Value;
            };

            _pictureBox.MouseMove += (s, e) =>
            {
                var pt = TraducirCoordenadas(e.Location);
                if (pt == null) return;

                if (!_arrastrando && _herramientaActual != SelectionTool.Edit)
                {
                    PixelApuntado?.Invoke(this, pt.Value);
                }

                if (_herramientaActual == SelectionTool.Edit && _indiceVerticeArrastrado != -1 && _poligonoEditando != null)
                {
                    _poligonoEditando.Puntos[_indiceVerticeArrastrado] = pt.Value;
                    _poligonoEditando.ActualizarPath();
                    Repintar();
                }
                else if (_arrastrando) { _actualArrastreImagen = pt.Value; Repintar(); }
            };

            _pictureBox.MouseUp += (s, e) =>
            {
                if (e.Button != MouseButtons.Left || _pictureBox.Image == null) return;
                if (_herramientaActual == SelectionTool.Edit && _indiceVerticeArrastrado != -1 && _poligonoEditando != null)
                {
                    _indiceVerticeArrastrado = -1; NuevaSeleccionRealizada?.Invoke(this, _poligonoEditando); RenderizarImagenAsync(); return;
                }
                if (!_arrastrando) return;
                _arrastrando = false;
                var pt = TraducirCoordenadas(e.Location);
                if (pt != null)
                {
                    _actualArrastreImagen = pt.Value;
                    int w = Math.Abs(_actualArrastreImagen.X - _inicioArrastreImagen.X);
                    int h = Math.Abs(_actualArrastreImagen.Y - _inicioArrastreImagen.Y);
                    Color colorRoi = new[] { Color.Cyan, Color.LimeGreen, Color.Orange, Color.HotPink, Color.Yellow }[Selecciones.Count % 5];
                    SelectionShape nuevaForma = null;

                    if (_herramientaActual == SelectionTool.Point || (w <= 2 && h <= 2)) nuevaForma = new PointShape(_inicioArrastreImagen, colorRoi);
                    else if (w > 2 || h > 2)
                    {
                        int x = Math.Min(_inicioArrastreImagen.X, _actualArrastreImagen.X), y = Math.Min(_inicioArrastreImagen.Y, _actualArrastreImagen.Y);
                        if (_herramientaActual == SelectionTool.Rectangle) nuevaForma = new RectShape(new Rectangle(x, y, w, h), colorRoi);
                        else if (_herramientaActual == SelectionTool.Circle) nuevaForma = new CircleShape(_inicioArrastreImagen, (int)Math.Sqrt(w * w + h * h), colorRoi);
                    }
                    if (nuevaForma != null) { Selecciones.Add(nuevaForma); NuevaSeleccionRealizada?.Invoke(this, nuevaForma); RenderizarImagenAsync(); }
                }
                Repintar();
            };

            _pictureBox.Paint += (s, e) =>
            {
                if (_pictureBox.Image == null) return;
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = Math.Min((float)_pictureBox.Width / _pictureBox.Image.Width, (float)_pictureBox.Height / _pictureBox.Image.Height);
                float ox = (_pictureBox.Width - (_pictureBox.Image.Width * scale)) / 2f, oy = (_pictureBox.Height - (_pictureBox.Image.Height * scale)) / 2f;
                var estadoOriginal = g.Save(); g.TranslateTransform(ox, oy); g.ScaleTransform(scale, scale);
                float grosorTrazo = 2f / scale;
                foreach (var roi in Selecciones) roi.DrawOn(g);

                if (_arrastrando)
                {
                    int x = Math.Min(_inicioArrastreImagen.X, _actualArrastreImagen.X), y = Math.Min(_inicioArrastreImagen.Y, _actualArrastreImagen.Y);
                    int w = Math.Abs(_inicioArrastreImagen.X - _actualArrastreImagen.X), h = Math.Abs(_inicioArrastreImagen.Y - _actualArrastreImagen.Y);
                    using var pen = new Pen(Color.Cyan, grosorTrazo) { DashStyle = DashStyle.Dash };
                    if (_herramientaActual == SelectionTool.Rectangle) g.DrawRectangle(pen, x, y, w, h);
                    else if (_herramientaActual == SelectionTool.Circle) { float r = (float)Math.Sqrt(w * w + h * h); g.DrawEllipse(pen, _inicioArrastreImagen.X - r, _inicioArrastreImagen.Y - r, r * 2, r * 2); }
                }
                g.Restore(estadoOriginal);
            };
        }

        private Point? TraducirCoordenadas(Point sc)
        {
            if (_pictureBox.Image == null) return null;
            float scale = Math.Min((float)_pictureBox.Width / _pictureBox.Image.Width, (float)_pictureBox.Height / _pictureBox.Image.Height);
            int x = (int)((sc.X - (_pictureBox.Width - (_pictureBox.Image.Width * scale)) / 2f) / scale);
            int y = (int)((sc.Y - (_pictureBox.Height - (_pictureBox.Image.Height * scale)) / 2f) / scale);
            if (x < 0 || x >= _pictureBox.Image.Width || y < 0 || y >= _pictureBox.Image.Height) return null;
            return new Point(x, y);
        }

        public void Repintar() => _pictureBox.Invalidate();
        public void OcultarProgreso() { _barraProgreso.Visible = false; _lblInfo.Text = "Lista para análisis."; _lblInfo.ForeColor = Color.DarkGray; }
        public void ActualizarProgreso(int p, string m) { if (!_barraProgreso.Visible) _barraProgreso.Visible = true; _barraProgreso.Value = Math.Clamp(p, 0, 100); _lblInfo.Text = m; _lblInfo.ForeColor = Color.LightSkyBlue; }
    }
}