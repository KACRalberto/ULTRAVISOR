using System;
using System.Drawing;
using System.Windows.Forms;
using WeifenLuo.WinFormsUI.Docking;

namespace WinFormsApp1.UI
{
    public class SegmentationPanel : DockContent
    {
        // Controles expuestos para que MainForm pueda leer sus valores
        public ComboBox DropFiltroEspacial { get; private set; }
        public ComboBox DropFiltroEspectral { get; private set; }
        public TrackBar SliderSensibilidadFondo { get; private set; }
        public TrackBar SliderSepararHojas { get; private set; }
        public TrackBar SliderErosion { get; private set; }
        public TrackBar SliderSuavizado { get; private set; }

        // Evento principal
        public event EventHandler EjecutarSegmentacion;

        public SegmentationPanel()
        {
            this.Text = "🧠 IA Segmentación y Filtros";
            this.BackColor = Color.FromArgb(30, 30, 35);
            this.AutoScroll = true; // Permite scroll si la pantalla es muy pequeña

            // Contenedor principal 100% responsivo
            // Contenedor principal (Cambiamos Fill por Top y activamos AutoSize)
            var tabla = new TableLayoutPanel
            {
                Dock = DockStyle.Top,  // <--- ESTA ES LA CLAVE PARA EL SCROLL
                AutoSize = true,       // <--- ESTA ES LA OTRA CLAVE
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Padding = new Padding(10),
                RowCount = 8
            };


            tabla.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            // --- 1. Menús Desplegables de Filtros ---
            DropFiltroEspacial = CrearComboBox(tabla, 0, "1. Filtro Espacial (Para la IA)",
                new[] { "Ninguno (Solo Gaussiano)", "Filtro de Mediana (Anti-Sal y Pimienta)", "CLAHE (Mejora de Contraste)", "Apertura Morfológica" });

            DropFiltroEspectral = CrearComboBox(tabla, 1, "2. Filtro Espectral (Para la Gráfica)",
                new[] { "Ninguno (Datos Crudos)", "Savitzky-Golay (Suavizado)", "Derivada Savitzky-Golay" });

            // --- 2. Sliders de Control de la IA ---
            SliderSensibilidadFondo = CrearFilaSlider(tabla, 2, "3. Sensibilidad de Fondo", "[-] Tolerante", "[+] Estricto", 1, 10, 5);
            SliderSepararHojas = CrearFilaSlider(tabla, 3, "4. Separación de Objetos", "[-] Menos", "[+] Más", 1, 10, 5);
            SliderErosion = CrearFilaSlider(tabla, 4, "5. Erosión de Bordes", "[-] Sin erosión", "[+] Máxima", 0, 15, 2);
            SliderSuavizado = CrearFilaSlider(tabla, 5, "6. Redondeo de Polígono", "[-] Fiel al píxel", "[+] Curvo", 1, 20, 5);

            // --- 3. Botón de Ejecución ---
            var btnEjecutar = new Button
            {
                Text = "⚡ EJECUTAR IA",
                BackColor = Color.MediumSeaGreen,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Height = 60,
                Dock = DockStyle.Fill, // Se adapta al ancho disponible
                Margin = new Padding(0, 20, 0, 20),
                Cursor = Cursors.Hand
            };
            btnEjecutar.FlatAppearance.BorderSize = 0;
            btnEjecutar.Click += (s, e) => EjecutarSegmentacion?.Invoke(this, EventArgs.Empty);

            tabla.Controls.Add(btnEjecutar, 0, 6);
            this.Controls.Add(tabla);
        }

        // Método auxiliar para crear listas desplegables responsivas
        private ComboBox CrearComboBox(TableLayoutPanel t, int fila, string titulo, string[] opciones)
        {
            var panel = new Panel { Dock = DockStyle.Fill, Height = 60, Margin = new Padding(0, 0, 0, 15) };
            var lbl = new Label { Text = titulo, ForeColor = Color.Orange, Dock = DockStyle.Top, Font = new Font("Segoe UI", 9, FontStyle.Bold), AutoSize = true, Padding = new Padding(0, 0, 0, 5) };
            var cb = new ComboBox { Dock = DockStyle.Bottom, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Color.FromArgb(45, 45, 50), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9) };

            cb.Items.AddRange(opciones);
            cb.SelectedIndex = 0; // Selecciona el primero por defecto

            panel.Controls.Add(cb);
            panel.Controls.Add(lbl);
            t.Controls.Add(panel, 0, fila);
            return cb;
        }

        // Método auxiliar para crear sliders con etiquetas dinámicas responsivos
        private TrackBar CrearFilaSlider(TableLayoutPanel t, int fila, string titulo, string minTxt, string maxTxt, int min, int max, int val)
        {
            var panel = new Panel { Dock = DockStyle.Fill, Height = 85, Margin = new Padding(0, 0, 0, 15) };
            var lblT = new Label { Text = titulo, ForeColor = Color.LightSkyBlue, Dock = DockStyle.Top, Font = new Font("Segoe UI", 9, FontStyle.Bold), AutoSize = true, Padding = new Padding(0, 0, 0, 5) };

            var pLabels = new Panel { Dock = DockStyle.Top, Height = 18 };
            var lMin = new Label { Text = minTxt, ForeColor = Color.IndianRed, Dock = DockStyle.Left, AutoSize = true, Font = new Font("Segoe UI", 8, FontStyle.Bold) };
            var lMax = new Label { Text = maxTxt, ForeColor = Color.MediumSeaGreen, Dock = DockStyle.Right, AutoSize = true, Font = new Font("Segoe UI", 8, FontStyle.Bold) };
            pLabels.Controls.Add(lMin);
            pLabels.Controls.Add(lMax);

            var trk = new TrackBar { Minimum = min, Maximum = max, Value = val, Dock = DockStyle.Top, TickStyle = TickStyle.None, Height = 30 };

            // Se añaden en orden inverso por la naturaleza del "Dock = Top"
            panel.Controls.Add(trk);
            panel.Controls.Add(pLabels);
            panel.Controls.Add(lblT);
            t.Controls.Add(panel, 0, fila);

            return trk;
        }
    }
}