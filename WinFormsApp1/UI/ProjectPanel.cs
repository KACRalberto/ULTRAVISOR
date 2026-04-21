using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using WeifenLuo.WinFormsUI.Docking;

namespace WinFormsApp1.UI
{
    public class ProjectPanel : DockContent
    {
        private ListBox _listaArchivos;
        private Label _lblDirectorio;
        private string[] _archivosActuales;

        // Evento para avisarle al cerebro (MainForm) que el usuario quiere cambiar de foto
        public event EventHandler<string> ImagenSeleccionada;

        public ProjectPanel()
        {
            this.Text = "📁 Explorador de Proyecto";
            this.BackColor = Color.FromArgb(30, 30, 35);
            ConfigurarInterfaz();
        }

        private void ConfigurarInterfaz()
        {
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 60, Padding = new Padding(10) };

            var btnCargarCarpeta = new Button
            {
                Text = "📂 Cargar Carpeta de Análisis",
                Dock = DockStyle.Top,
                Height = 35,
                BackColor = Color.MediumSeaGreen,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCargarCarpeta.FlatAppearance.BorderSize = 0;
            btnCargarCarpeta.Click += BtnCargarCarpeta_Click;

            _lblDirectorio = new Label
            {
                Text = "Ninguna carpeta seleccionada",
                Dock = DockStyle.Bottom,
                Height = 20,
                ForeColor = Color.DarkGray,
                Font = new Font("Segoe UI", 8, FontStyle.Italic),
                AutoEllipsis = true
            };

            pnlTop.Controls.Add(btnCargarCarpeta);
            pnlTop.Controls.Add(_lblDirectorio);

            _listaArchivos = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(20, 20, 25),
                ForeColor = Color.LightSkyBlue,
                Font = new Font("Segoe UI", 10),
                BorderStyle = BorderStyle.None,
                ItemHeight = 25,
                DrawMode = DrawMode.OwnerDrawFixed
            };

            // Diseño personalizado para que parezca un software profesional
            _listaArchivos.DrawItem += (s, e) =>
            {
                if (e.Index < 0) return;
                e.DrawBackground();
                bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

                using var brushBg = new SolidBrush(isSelected ? Color.FromArgb(50, 150, 250) : Color.FromArgb(20, 20, 25));
                using var brushText = new SolidBrush(isSelected ? Color.White : Color.LightSkyBlue);

                e.Graphics.FillRectangle(brushBg, e.Bounds);
                e.Graphics.DrawString(_listaArchivos.Items[e.Index].ToString(), e.Font, brushText, e.Bounds.X + 5, e.Bounds.Y + 3);
            };

            // Al hacer clic en un archivo, disparamos el evento
            _listaArchivos.SelectedIndexChanged += (s, e) =>
            {
                if (_listaArchivos.SelectedIndex >= 0 && _archivosActuales != null)
                {
                    ImagenSeleccionada?.Invoke(this, _archivosActuales[_listaArchivos.SelectedIndex]);
                }
            };

            this.Controls.Add(_listaArchivos);
            this.Controls.Add(pnlTop);
        }

        private void BtnCargarCarpeta_Click(object sender, EventArgs e)
        {
            using var fbd = new FolderBrowserDialog { Description = "Selecciona la carpeta con tus archivos .hdr" };
            if (fbd.ShowDialog() == DialogResult.OK)
            {
                _lblDirectorio.Text = fbd.SelectedPath;
                CargarArchivosDeCarpeta(fbd.SelectedPath);
            }
        }

        public void CargarArchivosDeCarpeta(string ruta)
        {
            try
            {
                // Filtramos solo los archivos soportados (HDR de ENVI)
                _archivosActuales = Directory.GetFiles(ruta, "*.hdr");
                _listaArchivos.Items.Clear();

                if (_archivosActuales.Length == 0)
                {
                    MessageBox.Show("No se encontraron archivos .hdr en esta carpeta.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                foreach (var file in _archivosActuales)
                {
                    _listaArchivos.Items.Add("🥑 " + Path.GetFileNameWithoutExtension(file));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al leer la carpeta: " + ex.Message);
            }
        }
    }
}