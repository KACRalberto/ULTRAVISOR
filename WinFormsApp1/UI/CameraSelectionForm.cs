using System;
using System.Drawing;
using System.Windows.Forms;

namespace WinFormsApp1.UI // <-- Recuerda poner tu namespace correcto
{
    public class CameraSelectionForm : Form
    {
        public string CamaraSeleccionada { get; private set; } = "";

        public CameraSelectionForm()
        {
            this.Text = "ULTRAVISOR - Configuración Inicial";
            this.Size = new Size(600, 400);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(30, 30, 35);
            this.ForeColor = Color.White;

            var lblTitulo = new Label
            {
                Text = "¿Qué rango espectral / cámara vas a utilizar?",
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                Dock = DockStyle.Top,
                TextAlign = ContentAlignment.MiddleCenter,
                Height = 80
            };

            var panelBotones = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(40),
                AutoScroll = false
            };

            // Creamos los botones basados en tu programa SEGMENTATOR
            var opciones = new string[]
            {
                "✨ Autodetectar (Según archivo)",
                "VIS-NIR SPECIM 1",
                "SWIR SPECIM 2",
                "VIS-NIR IDS",
                "SWIR HEADWALL",
                "SWIR SX25"
            };

            foreach (var op in opciones)
            {
                var btn = new Button
                {
                    Text = op,
                    Width = 220,
                    Height = 60,
                    Margin = new Padding(10),
                    Font = new Font("Segoe UI", 10, FontStyle.Bold),
                    BackColor = op.StartsWith("✨") ? Color.FromArgb(204, 122, 0) : Color.FromArgb(0, 122, 204),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = 0;

                btn.Click += (s, e) =>
                {
                    CamaraSeleccionada = op.StartsWith("✨") ? "AUTO" : op;
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                };

                panelBotones.Controls.Add(btn);
            }

            this.Controls.Add(panelBotones);
            this.Controls.Add(lblTitulo);
        }
    }
}