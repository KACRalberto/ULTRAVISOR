using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using WeifenLuo.WinFormsUI.Docking;
using ScottPlot;
using WinFormsApp1.Core;

namespace WinFormsApp1.UI
{
    // Objeto para recordar las firmas y no tener que leer la RAM otra vez
    public class CurvaGuardada
    {
        public double[] Xs;
        public double[] YsRaw;
        public Color ColorLinea;
        public string Etiqueta;
        public int Pixeles;
    }

    public class SpectralPanel : DockContent
    {
        private FormsPlot _plot;
        private DataGridView _tablaDatos;
        private ComboBox _dropFiltro;

        private List<CurvaGuardada> _curvas = new();
        private double[] _goldenStandardRaw;
        private string _goldenName;

        private ScottPlot.Plottable.ScatterPlot _liveScatter;
        private double[] _liveRawXs;
        private double[] _liveRawYs;

        public SpectralPanel()
        {
            this.Text = "📊 Analytics: Quimiometría y Matching Espectral";
            this.BackColor = Color.FromArgb(30, 30, 35);
            ConfigurarInterfaz();
        }

        private void ConfigurarInterfaz()
        {
            var toolBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(40, 40, 45), Padding = new Padding(5) };

            // NUEVO: El Selector de Preprocesamiento Quimiométrico
            _dropFiltro = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(45, 45, 50),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Width = 200,
                Margin = new Padding(0, 5, 15, 0)
            };
            _dropFiltro.Items.AddRange(new string[] { "⚪ Raw (Datos Crudos)", "🌿 Savitzky-Golay (Suavizado)", "📈 1ª Derivada", "☀️ SNV (Filtro de Sombras)", "📏 Normalización Min-Max" });
            _dropFiltro.SelectedIndex = 0;
            _dropFiltro.SelectedIndexChanged += (s, e) => RefrescarPanelCompleto();

            var btnGolden = new Button { Text = "⭐ Fijar Standard", FlatStyle = FlatStyle.Flat, ForeColor = Color.Gold, AutoSize = true, Cursor = Cursors.Hand };
            var btnExportarDatos = new Button { Text = "💾 CSV", FlatStyle = FlatStyle.Flat, ForeColor = Color.LightGreen, AutoSize = true, Cursor = Cursors.Hand };
            var btnExportarGraf = new Button { Text = "📸 PNG", FlatStyle = FlatStyle.Flat, ForeColor = Color.LightSkyBlue, AutoSize = true, Cursor = Cursors.Hand };

            btnGolden.Click += BtnGolden_Click;
            btnExportarDatos.Click += BtnExportarDatos_Click;
            btnExportarGraf.Click += (s, e) => { using var sfd = new SaveFileDialog { Filter = "PNG Image|*.png" }; if (sfd.ShowDialog() == DialogResult.OK) _plot.Plot.SaveFig(sfd.FileName); };

            toolBar.Controls.AddRange(new Control[] { _dropFiltro, btnGolden, btnExportarDatos, btnExportarGraf });

            _tablaDatos = new DataGridView
            {
                Dock = DockStyle.Bottom,
                Height = 150,
                BackgroundColor = Color.FromArgb(20, 20, 25),
                ForeColor = Color.Black,
                AllowUserToAddRows = false,
                ReadOnly = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect
            };
            _tablaDatos.Columns.Add("ColROI", "Etiqueta ROI");
            _tablaDatos.Columns.Add("ColArea", "Área (px)");
            _tablaDatos.Columns.Add("ColMean", "Media");
            _tablaDatos.Columns.Add("ColMax", "Máximo");
            _tablaDatos.Columns.Add("ColSAM", "SAM Match");

            _plot = new FormsPlot { Dock = DockStyle.Fill, BackColor = Color.FromArgb(30, 30, 35) };
            _plot.Plot.Style(ScottPlot.Style.Black);
            _plot.Plot.XLabel("Longitud de Onda (nm)");
            _plot.Plot.YLabel("Intensidad Transformada");

            this.Controls.Add(_plot);
            this.Controls.Add(_tablaDatos);
            this.Controls.Add(toolBar);
        }

        // Ahora recibimos los datos CRUDOS y los guardamos
        public void GraficarCurva(double[] xs, double[] ysRaw, Color color, string etiqueta, int pixeles)
        {
            _curvas.Add(new CurvaGuardada { Xs = xs, YsRaw = ysRaw, ColorLinea = color, Etiqueta = etiqueta, Pixeles = pixeles });
            RefrescarPanelCompleto();
        }

        public void ActualizarPixelEnVivo(double[] xs, double[] ysRaw)
        {
            _liveRawXs = xs;
            _liveRawYs = ysRaw;

            // Aplicamos el filtro en tiempo real al píxel
            string filtroActivo = _dropFiltro.SelectedItem.ToString();
            double[] yProcesado = Quimiometria.AplicarFiltro(ysRaw, filtroActivo);

            if (_liveScatter == null)
            {
                _liveScatter = _plot.Plot.AddScatterLines(xs, yProcesado, Color.White, 1f);
                _liveScatter.LineStyle = LineStyle.Dash;
                _liveScatter.Label = "Píxel en Vivo";
                _plot.Plot.Legend(true, Alignment.UpperRight);
            }
            else
            {
                _liveScatter.Update(xs, yProcesado);
            }

            _plot.Refresh(false, false);
        }

        // LA MAGIA: Recalcula toda la interfaz al instante cuando cambias de filtro
        private void RefrescarPanelCompleto()
        {
            _plot.Plot.Clear();
            _tablaDatos.Rows.Clear();
            _liveScatter = null; // Reiniciamos el hilo del píxel

            string filtroActivo = _dropFiltro.SelectedItem.ToString();

            // Procesamos el Golden Standard si existe
            double[] goldenProcesado = null;
            if (_goldenStandardRaw != null) goldenProcesado = Quimiometria.AplicarFiltro(_goldenStandardRaw, filtroActivo);

            foreach (var curva in _curvas)
            {
                double[] yProcesado = Quimiometria.AplicarFiltro(curva.YsRaw, filtroActivo);

                _plot.Plot.AddScatterLines(curva.Xs, yProcesado, curva.ColorLinea, 2, label: curva.Etiqueta);

                double mean = yProcesado.Average();
                double max = yProcesado.Max();

                string similitud = "N/A";
                if (goldenProcesado != null && goldenProcesado.Length == yProcesado.Length)
                {
                    similitud = $"{CalcularSAM(goldenProcesado, yProcesado):F2} %";
                }

                int rowIndex = _tablaDatos.Rows.Add(curva.Etiqueta, curva.Pixeles, $"{mean:F4}", $"{max:F4}", similitud);
                _tablaDatos.Rows[rowIndex].Tag = curva.YsRaw; // Guardamos el Raw en la fila para el botón Golden Standard
            }

            // Restauramos el píxel vivo si estaba activo
            if (_liveRawYs != null) ActualizarPixelEnVivo(_liveRawXs, _liveRawYs);
            else _plot.Refresh();
        }

        private double CalcularSAM(double[] A, double[] B)
        {
            double sumAB = 0, sumA2 = 0, sumB2 = 0;
            for (int i = 0; i < A.Length; i++)
            {
                sumAB += A[i] * B[i]; sumA2 += A[i] * A[i]; sumB2 += B[i] * B[i];
            }
            double den = Math.Sqrt(sumA2) * Math.Sqrt(sumB2);
            if (den == 0) return 0;
            double cosTheta = Math.Clamp(sumAB / den, -1.0, 1.0);
            return Math.Max(0, 100.0 * (1.0 - (Math.Acos(cosTheta) / (Math.PI / 2.0))));
        }

        private void BtnGolden_Click(object sender, EventArgs e)
        {
            if (_tablaDatos.SelectedRows.Count == 0) { MessageBox.Show("Selecciona un ROI en la tabla primero."); return; }
            var row = _tablaDatos.SelectedRows[0];
            _goldenStandardRaw = row.Tag as double[]; // Guardamos el RAW como golden standard
            _goldenName = row.Cells[0].Value.ToString();
            MessageBox.Show($"'{_goldenName}' fijado como Standard.\nCambiando de filtro también actualizará el estándar.", "SAM Activado");
            RefrescarPanelCompleto(); // Recalculamos la tabla de inmediato
        }

        private void BtnExportarDatos_Click(object sender, EventArgs e)
        {
            if (_tablaDatos.Rows.Count == 0) return;
            using var sfd = new SaveFileDialog { Filter = "CSV Excel|*.csv" };
            if (sfd.ShowDialog() == DialogResult.OK)
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("ROI,Area,Mean,Max,Similitud_SAM");
                foreach (DataGridViewRow row in _tablaDatos.Rows)
                    sb.AppendLine($"{row.Cells[0].Value},{row.Cells[1].Value},{row.Cells[2].Value},{row.Cells[3].Value},{row.Cells[4].Value}");
                System.IO.File.WriteAllText(sfd.FileName, sb.ToString());
            }
        }

        public void LimpiarGrafico()
        {
            _curvas.Clear();
            _liveRawYs = null;
            RefrescarPanelCompleto();
        }
    }
}