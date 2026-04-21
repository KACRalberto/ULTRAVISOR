using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WinFormsApp1.Core;

namespace WinFormsApp1.UI
{
    public class BatchForm : Form
    {
        private TextBox _txtOrigen, _txtDestino;
        private ProgressBar _barraProgreso;
        private Label _lblEstado;
        private Button _btnIniciar;
        private CheckBox _chkExportarCsv; // NUEVO: El control del Santo Grial

        private int _sens, _sep, _ero, _sua;
        private string _fEspacial, _fEspectral;
        private Rectangle? _boxGuia;

        public BatchForm(int sens, int sep, int ero, int sua, string fEspacial, string fEspectral, Rectangle? boxGuia)
        {
            _sens = sens; _sep = sep; _ero = ero; _sua = sua;
            _fEspacial = fEspacial; _fEspectral = fEspectral;
            _boxGuia = boxGuia;

            ConfigurarVentana();
            if (_boxGuia.HasValue) this.Text += " [MODO GUÍA ACTIVO]";
        }

        private void ConfigurarVentana()
        {
            this.Text = "⚙️ Procesamiento por Lotes (Batch Engine)";
            this.Size = new Size(500, 400); // Un poco más alto para el nuevo botón
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.BackColor = Color.FromArgb(30, 30, 35);
            this.ForeColor = Color.White;

            var lblOrigen = new Label { Text = "Carpeta Origen (Archivos .hdr):", AutoSize = true, Location = new Point(20, 20), Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            _txtOrigen = new TextBox { Location = new Point(20, 45), Width = 350, BackColor = Color.FromArgb(45, 45, 50), ForeColor = Color.White, ReadOnly = true };
            var btnOrigen = new Button { Text = "📁 Buscar", Location = new Point(380, 44), Width = 80, BackColor = Color.DimGray, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            btnOrigen.Click += (s, e) => ElegirCarpeta(_txtOrigen);

            var lblDestino = new Label { Text = "Carpeta Destino (Salida ENVI .hdr):", AutoSize = true, Location = new Point(20, 90), Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            _txtDestino = new TextBox { Location = new Point(20, 115), Width = 350, BackColor = Color.FromArgb(45, 45, 50), ForeColor = Color.White, ReadOnly = true };
            var btnDestino = new Button { Text = "📁 Buscar", Location = new Point(380, 114), Width = 80, BackColor = Color.DimGray, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            btnDestino.Click += (s, e) => ElegirCarpeta(_txtDestino);

            var lblInfo = new Label { Text = $"IA -> Sens: {_sens} | Ero: {_ero} | Espacial: {_fEspacial}", Location = new Point(20, 160), AutoSize = true, ForeColor = Color.DarkGray };

            // NUEVO: Casilla para activar la extracción de datos
            _chkExportarCsv = new CheckBox
            {
                Text = "📊 Generar archivo Excel/CSV con firmas espectrales medias",
                Location = new Point(20, 190),
                AutoSize = true,
                Checked = true, // Activado por defecto porque es brutal
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                ForeColor = Color.Gold
            };

            _barraProgreso = new ProgressBar { Location = new Point(20, 230), Width = 440, Height = 15, Style = ProgressBarStyle.Continuous };
            _lblEstado = new Label { Text = "Esperando...", Location = new Point(20, 250), AutoSize = true, ForeColor = Color.LightSkyBlue };

            _btnIniciar = new Button { Text = "▶ INICIAR AUTO-SEGMENTACIÓN LOTE", Location = new Point(20, 280), Width = 440, Height = 45, BackColor = Color.MediumSeaGreen, Font = new Font("Segoe UI", 10, FontStyle.Bold), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            _btnIniciar.FlatAppearance.BorderSize = 0;
            _btnIniciar.Click += async (s, e) => await ProcesarLoteAsync();

            this.Controls.AddRange(new Control[] { lblOrigen, _txtOrigen, btnOrigen, lblDestino, _txtDestino, btnDestino, lblInfo, _chkExportarCsv, _barraProgreso, _lblEstado, _btnIniciar });
        }

        private void ElegirCarpeta(TextBox txt)
        {
            using var fbd = new FolderBrowserDialog();
            if (fbd.ShowDialog() == DialogResult.OK) txt.Text = fbd.SelectedPath;
        }

        private async Task ProcesarLoteAsync()
        {
            if (string.IsNullOrEmpty(_txtOrigen.Text) || string.IsNullOrEmpty(_txtDestino.Text))
            {
                MessageBox.Show("Selecciona las carpetas de origen y destino."); return;
            }

            var archivosHdr = Directory.GetFiles(_txtOrigen.Text, "*.hdr");
            if (archivosHdr.Length == 0) { MessageBox.Show("No hay archivos .hdr en origen."); return; }

            _btnIniciar.Enabled = false;
            _barraProgreso.Maximum = archivosHdr.Length;
            int procesados = 0;

            // --- PREPARACIÓN DEL CSV ---
            string rutaCsv = Path.Combine(_txtDestino.Text, "dataset_espectral.csv");
            bool csvInicializado = false;

            foreach (var rutaHdr in archivosHdr)
            {
                string nombreArchivo = Path.GetFileName(rutaHdr);
                _lblEstado.ForeColor = Color.LightSkyBlue;
                _lblEstado.Text = $"Analizando y recortando: {nombreArchivo}...";

                try
                {
                    var cubo = await Task.Run(() => HyperspectralCube.Load(rutaHdr, new Progress<int>()));
                    var bmp = await Task.Run(() => BliRenderer.RenderBand(cubo, cubo.Bands / 2, new BliRenderOptions { Colormap = BliColormap.Grayscale }));
                    var poligonos = await PythonBridge.SegmentarConIA(bmp, _sens, _sep, _ero, _sua, _fEspacial, _boxGuia);

                    if (poligonos.Count > 0)
                    {
                        var roiPrincipal = new PolygonShape(poligonos[0], Color.Cyan);
                        string rutaSalidaHdr = Path.Combine(_txtDestino.Text, Path.GetFileNameWithoutExtension(rutaHdr) + "_segmented.hdr");
                        string rutaSalidaRaw = Path.Combine(_txtDestino.Text, Path.GetFileNameWithoutExtension(rutaHdr) + "_segmented.raw");

                        // 1. Exportar la imagen limpia
                        await ExportarCuboMaskedEnviAsync(cubo, roiPrincipal, rutaSalidaHdr, rutaSalidaRaw);

                        // 2. EXTRAER DATOS Y AÑADIRLOS AL CSV
                        if (_chkExportarCsv.Checked)
                        {
                            double[] espectro = await ExtraerEspectroMedioAsync(cubo, roiPrincipal);

                            // Si es el primer archivo, creamos las cabeceras del CSV
                            if (!csvInicializado)
                            {
                                var sbHeaders = new StringBuilder("Nombre_Archivo,");
                                if (cubo.Header.Wavelengths != null && cubo.Header.Wavelengths.Count == cubo.Bands)
                                    sbHeaders.AppendLine(string.Join(",", cubo.Header.Wavelengths.Select(w => $"Onda_{w}nm")));
                                else
                                    sbHeaders.AppendLine(string.Join(",", Enumerable.Range(1, cubo.Bands).Select(b => $"Banda_{b}")));

                                File.WriteAllText(rutaCsv, sbHeaders.ToString());
                                csvInicializado = true;
                            }

                            // Añadimos la fila de este aguacate al archivo
                            var fila = $"{nombreArchivo}," + string.Join(",", espectro.Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                            File.AppendAllText(rutaCsv, fila + Environment.NewLine);
                        }
                    }
                    else
                    {
                        _lblEstado.ForeColor = Color.Orange;
                        _lblEstado.Text = $"Atención: IA no encontró nada en {nombreArchivo} (Ignorado)";
                        await Task.Delay(1000);
                    }
                }
                catch (Exception ex)
                {
                    _lblEstado.ForeColor = Color.IndianRed;
                    _lblEstado.Text = $"Error crítico en {nombreArchivo}: {ex.Message}";
                    await Task.Delay(2000);
                }

                procesados++;
                _barraProgreso.Value = procesados;
            }

            _lblEstado.Text = $"¡Procesamiento por lotes finalizado! ({procesados}/{archivosHdr.Length})";
            _lblEstado.ForeColor = Color.LimeGreen;
            _btnIniciar.Enabled = true;
            System.Media.SystemSounds.Asterisk.Play();
        }

        // MOTOR MATEMÁTICO MULTIHILO PARA EL CSV
        // MOTOR MATEMÁTICO MULTIHILO PARA EL CSV
        private async Task<double[]> ExtraerEspectroMedioAsync(HyperspectralCube cubo, PolygonShape roi)
        {
            return await Task.Run(() =>
            {
                int numBandas = cubo.Bands;
                double[] espectro = new double[numBandas];
                var bounds = roi.BoundingBox;

                // Mapa ultrarrápido desde RAM
                bool[,] mascaraRoi = roi.GetRasterMask();

                Parallel.For(0, numBandas, b =>
                {
                    float[,] bandaData = cubo.GetBand(b);
                    double sumaBanda = 0;
                    int pixelesValidos = 0;

                    for (int y = 0; y < bounds.Height; y++)
                    {
                        int imgY = bounds.Y + y;
                        if (imgY < 0 || imgY >= cubo.Lines) continue;

                        for (int x = 0; x < bounds.Width; x++)
                        {
                            int imgX = bounds.X + x;
                            if (imgX < 0 || imgX >= cubo.Samples) continue;

                            if (mascaraRoi[y, x])
                            {
                                float valor = bandaData[imgY, imgX];
                                if (!float.IsNaN(valor))
                                {
                                    sumaBanda += valor;
                                    pixelesValidos++;
                                }
                            }
                        }
                    }
                    espectro[b] = pixelesValidos > 0 ? sumaBanda / pixelesValidos : 0;
                });

                return espectro;
            });
        }

        private async Task ExportarCuboMaskedEnviAsync(HyperspectralCube cubo, SelectionShape roi, string rutaHdr, string rutaRaw)
        {
            // Usamos la matriz local y la trasladamos a tamaño real de imagen
            bool[,] maskLocal = roi.GetRasterMask();
            bool[,] mascaraCompleta = new bool[cubo.Lines, cubo.Samples];
            var bounds = roi.BoundingBox;

            for (int y = 0; y < bounds.Height; y++)
            {
                int imgY = bounds.Y + y;
                if (imgY < 0 || imgY >= cubo.Lines) continue;
                for (int x = 0; x < bounds.Width; x++)
                {
                    int imgX = bounds.X + x;
                    if (imgX < 0 || imgX >= cubo.Samples) continue;
                    mascaraCompleta[imgY, imgX] = maskLocal[y, x];
                }
            }

            await Task.Run(() =>
            {
                using (var fs = new FileStream(rutaRaw, FileMode.Create))
                using (var bw = new BinaryWriter(fs))
                {
                    for (int b = 0; b < cubo.Bands; b++)
                    {
                        float[,] banda = cubo.GetBand(b);
                        for (int y = 0; y < cubo.Lines; y++)
                        {
                            for (int x = 0; x < cubo.Samples; x++)
                            {
                                if (mascaraCompleta[y, x]) bw.Write(banda[y, x]);
                                else bw.Write(0.0f);
                            }
                        }
                    }
                }

                using (var sw = new StreamWriter(rutaHdr))
                {
                    sw.WriteLine("ENVI");
                    sw.WriteLine("description = { ULTRAVISOR Segmented Cube - Background removed }");
                    sw.WriteLine($"samples = {cubo.Samples}");
                    sw.WriteLine($"lines = {cubo.Lines}");
                    sw.WriteLine($"bands = {cubo.Bands}");
                    sw.WriteLine("header offset = 0");
                    sw.WriteLine("file type = ENVI Standard");
                    sw.WriteLine("data type = 4");
                    sw.WriteLine("interleave = bsq");
                    sw.WriteLine("byte order = 0");

                    if (cubo.Header.Wavelengths != null && cubo.Header.Wavelengths.Count > 0)
                    {
                        sw.WriteLine("wavelength units = Nanometers");
                        sw.WriteLine("wavelength = {\n" + string.Join(", ", cubo.Header.Wavelengths) + "\n}");
                    }
                }
            });
        }
    }
}