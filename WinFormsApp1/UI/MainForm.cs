using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using WeifenLuo.WinFormsUI.Docking;
using WinFormsApp1.Core;

namespace WinFormsApp1.UI
{
    public class MainForm : Form
    {
        private DockPanel _dockPanel = null!;
        private VisorPanel _visorPanel = null!;
        private SpectralPanel _spectralPanel = null!;
        private SegmentationPanel _segmentationPanel = null!;
        private ProjectPanel _projectPanel = null!;
        private HyperspectralCube _cuboActivo;

        // --- LA MAGIA DE SPECIMEN: LA CACHÉ 3D EN RAM ---
        private float[][,] _matrizRAM;

        // Variables del Game Loop (Alto Rendimiento)
        private System.Windows.Forms.Timer _timerLivePixel;
        private Point _pixelActualRaton = new Point(-1, -1);
        private Point _pixelYaDibujado = new Point(-1, -1);
        private bool _dibujandoGrafica = false;
        private double[] _bufferEspectroEnVivo;
        private double[] _bufferLongitudesOnda;

        public MainForm()
        {
            this.Text = "ULTRAVISOR - Plataforma de Fenotipado Hiperespectral";
            this.Size = new Size(1366, 768);
            this.IsMdiContainer = true;
            this.KeyPreview = true;
            this.KeyDown += MainForm_KeyDown;

            ConfigurarMenu();

            _dockPanel = new DockPanel { Dock = DockStyle.Fill, Theme = new VS2015DarkTheme(), DocumentStyle = DocumentStyle.DockingWindow };
            this.Controls.Add(_dockPanel);

            _projectPanel = new ProjectPanel();
            _projectPanel.Show(_dockPanel, DockState.DockLeft);
            _projectPanel.ImagenSeleccionada += async (s, ruta) => await CargarHipercuboAsync(ruta);

            _visorPanel = new VisorPanel();
            _visorPanel.ArchivoSoltado += async (s, ruta) => await CargarHipercuboAsync(ruta);
            _visorPanel.Show(_dockPanel, DockState.Document);

            _spectralPanel = new SpectralPanel();
            _spectralPanel.Show(_dockPanel, DockState.DockBottom);

            _segmentationPanel = new SegmentationPanel();
            _segmentationPanel.Show(_dockPanel, DockState.DockRight);
            _segmentationPanel.EjecutarSegmentacion += async (s, e) => await ProcesarSegmentacionIA();

            _visorPanel.SeleccionesBorradas += (s, e) => _spectralPanel.LimpiarGrafico();
            _visorPanel.NuevaSeleccionRealizada += async (s, shape) => await ExtraerYGraficarROIAsync(shape);

            _visorPanel.PixelApuntado += (s, pt) => _pixelActualRaton = pt;

            _timerLivePixel = new System.Windows.Forms.Timer { Interval = 33 }; // 30 FPS
            _timerLivePixel.Tick += TimerLivePixel_Tick;
            _timerLivePixel.Start();
        }

        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete) _visorPanel.BorrarSeleccionada();
        }

        private void ConfigurarMenu()
        {
            var menuStrip = new MenuStrip { BackColor = Color.FromArgb(45, 45, 50), ForeColor = Color.White };
            var menuArchivo = new ToolStripMenuItem("Archivo");
            var btnBatch = new ToolStripMenuItem("⚙️ Procesamiento Lotes (Batch)...");

            btnBatch.Click += (s, e) =>
            {
                int sens = _segmentationPanel.SliderSensibilidadFondo.Value;
                int sep = _segmentationPanel.SliderSepararHojas.Value;
                int ero = _segmentationPanel.SliderErosion.Value;
                int sua = _segmentationPanel.SliderSuavizado.Value;
                string fEsp = _segmentationPanel.DropFiltroEspacial.SelectedItem.ToString();
                string fSpec = _segmentationPanel.DropFiltroEspectral.SelectedItem.ToString();

                Rectangle? cajaGuia = _visorPanel.Selecciones.Count > 0 ? _visorPanel.Selecciones[0].BoundingBox : null;

                using var formLote = new BatchForm(sens, sep, ero, sua, fEsp, fSpec, cajaGuia);
                formLote.ShowDialog(this);
            };

            menuArchivo.DropDownItems.Add(btnBatch);
            menuStrip.Items.Add(menuArchivo);
            this.MainMenuStrip = menuStrip;
            this.Controls.Add(menuStrip);
        }

        private async Task CargarHipercuboAsync(string rutaHdr)
        {
            try
            {
                this.Cursor = Cursors.WaitCursor;
                _timerLivePixel.Stop(); // Paramos el motor mientras cargamos

                var reportero = new Progress<int>(p => _visorPanel.ActualizarProgreso(p, $"Cargando archivo... {p}%"));
                _cuboActivo = await Task.Run(() => HyperspectralCube.Load(rutaHdr, reportero));

                // --- INYECCIÓN EN RAM (PRE-FETCHING) ---
                _visorPanel.ActualizarProgreso(100, "Construyendo Matriz RAM (Alto Rendimiento)...");
                _matrizRAM = new float[_cuboActivo.Bands][,];

                await Task.Run(() =>
                {
                    Parallel.For(0, _cuboActivo.Bands, b =>
                    {
                        _matrizRAM[b] = _cuboActivo.GetBand(b);
                    });
                });

                _bufferEspectroEnVivo = null;
                _visorPanel.SetCubo(_cuboActivo, "AutoDetectada");
                this.Text = $"ULTRAVISOR - {Path.GetFileName(rutaHdr)}";

                _timerLivePixel.Start(); // Volvemos a encender el motor
            }
            catch (Exception ex) { MessageBox.Show("Error al cargar: " + ex.Message); }
            finally { this.Cursor = Cursors.Default; _visorPanel.OcultarProgreso(); }
        }

        private void TimerLivePixel_Tick(object sender, EventArgs e)
        {
            // Solo dibujamos si tenemos la matriz en RAM lista y el ratón se ha movido
            if (_matrizRAM == null || _pixelActualRaton == _pixelYaDibujado || _dibujandoGrafica) return;

            _dibujandoGrafica = true;
            Point pt = _pixelActualRaton;

            try
            {
                int numBandas = _cuboActivo.Bands;

                // Reciclaje de Arrays para no saturar al Garbage Collector
                if (_bufferEspectroEnVivo == null || _bufferEspectroEnVivo.Length != numBandas)
                {
                    _bufferEspectroEnVivo = new double[numBandas];
                    _bufferLongitudesOnda = _cuboActivo.Header.Wavelengths?.ToArray() ?? Enumerable.Range(1, numBandas).Select(i => (double)i).ToArray();
                }

                // LECTURA DESDE LA MATRIZ RAM (Costo: 0 milisegundos)
                for (int b = 0; b < numBandas; b++)
                {
                    float valor = _matrizRAM[b][pt.Y, pt.X];
                    _bufferEspectroEnVivo[b] = float.IsNaN(valor) ? 0 : valor;
                }

                // Enviamos los datos RAW al SpectralPanel, él se encarga de aplicar SNV, Derivadas, etc.
                _spectralPanel.ActualizarPixelEnVivo(_bufferLongitudesOnda, _bufferEspectroEnVivo);

                _pixelYaDibujado = pt;
            }
            catch { }
            finally { _dibujandoGrafica = false; }
        }

        private async Task ExtraerYGraficarROIAsync(SelectionShape shape)
        {
            if (_matrizRAM == null) return;
            if (_visorPanel.Selecciones.Contains(shape)) _spectralPanel.LimpiarGrafico();

            this.Cursor = Cursors.WaitCursor;

            try
            {
                int numBandas = _cuboActivo.Bands;
                double[] espectroCrudoMedio = new double[numBandas];
                var bounds = shape.BoundingBox;

                int indiceRoi = _visorPanel.Selecciones.IndexOf(shape) + 1;
                string etiqueta = $"ROI {indiceRoi}";

                _visorPanel.ActualizarProgreso(30, $"Extrayendo {etiqueta}...");

                bool[,] mascaraRoi = shape.GetRasterMask();
                int pixelesTotales = 0;

                await Task.Run(() =>
                {
                    // Contamos los píxeles de forma segura en multihilo
                    for (int y = 0; y < bounds.Height; y++)
                        for (int x = 0; x < bounds.Width; x++)
                            if (mascaraRoi[y, x]) System.Threading.Interlocked.Increment(ref pixelesTotales);

                    Parallel.For(0, numBandas, b =>
                    {
                        // LECTURA DIRECTA DE LA MATRIZ RAM
                        float[,] bandaData = _matrizRAM[b];
                        double sumaBanda = 0;

                        for (int y = 0; y < bounds.Height; y++)
                        {
                            int imgY = bounds.Y + y;
                            if (imgY < 0 || imgY >= _cuboActivo.Lines) continue;

                            for (int x = 0; x < bounds.Width; x++)
                            {
                                int imgX = bounds.X + x;
                                if (imgX < 0 || imgX >= _cuboActivo.Samples) continue;

                                if (mascaraRoi[y, x])
                                {
                                    float valor = bandaData[imgY, imgX];
                                    if (!float.IsNaN(valor))
                                    {
                                        sumaBanda += valor;
                                    }
                                }
                            }
                        }
                        espectroCrudoMedio[b] = pixelesTotales > 0 ? sumaBanda / pixelesTotales : 0;
                    });
                });

                double[] wls = _cuboActivo.Header.Wavelengths?.ToArray() ?? Enumerable.Range(1, numBandas).Select(i => (double)i).ToArray();

                // Enviamos RAW. El SpectralPanel y el motor Quimiométrico harán la magia matemática
                _spectralPanel.GraficarCurva(wls, espectroCrudoMedio, shape.Color, etiqueta, pixelesTotales);
            }
            finally
            {
                this.Cursor = Cursors.Default;
                _visorPanel.OcultarProgreso();
            }
        }

        private async Task ProcesarSegmentacionIA()
        {
            if (_matrizRAM == null) return;
            this.Cursor = Cursors.WaitCursor;
            _visorPanel.ActualizarProgreso(20, "IA procesando imagen...");

            try
            {
                int sens = _segmentationPanel.SliderSensibilidadFondo.Value;
                int sep = _segmentationPanel.SliderSepararHojas.Value;
                int ero = _segmentationPanel.SliderErosion.Value;
                int sua = _segmentationPanel.SliderSuavizado.Value;
                string fEspacial = _segmentationPanel.DropFiltroEspacial.SelectedItem.ToString();

                Rectangle? cajaGuia = null;
                if (_visorPanel.Selecciones.Count > 0) cajaGuia = _visorPanel.Selecciones[0].BoundingBox;

                // Leemos la banda central directamente desde la RAM para dársela a la IA
                var bmp = await Task.Run(() => BliRenderer.RenderBand(_cuboActivo, _cuboActivo.Bands / 2, new BliRenderOptions { Colormap = BliColormap.Grayscale }));

                var poligonos = await PythonBridge.SegmentarConIA(bmp, sens, sep, ero, sua, fEspacial, cajaGuia);

                _visorPanel.Selecciones.Clear();
                _spectralPanel.LimpiarGrafico();

                Color[] colores = { Color.Cyan, Color.LimeGreen, Color.Orange, Color.HotPink, Color.Yellow };
                foreach (var pts in poligonos)
                {
                    var nuevaForma = new PolygonShape(pts, colores[_visorPanel.Selecciones.Count % colores.Length]);
                    _visorPanel.Selecciones.Add(nuevaForma);
                    await ExtraerYGraficarROIAsync(nuevaForma);
                }

                _visorPanel.Repintar();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Fallo de IA", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { this.Cursor = Cursors.Default; _visorPanel.OcultarProgreso(); }
        }
    }
}