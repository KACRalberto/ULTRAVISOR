using System;
using System.IO;
using System.Windows.Forms;
using WinFormsApp1.Core;
using WinFormsApp1.UI;   

namespace WinFormsApp1
{
    internal static class Program
    {
        // Variable global para que todo el programa sepa qué cámara se eligió
        public static string CamaraActiva = "";

        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            // 1. MOSTRAR SELECCIÓN DE CÁMARA
            using (var dialog = new CameraSelectionForm())
            {
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    // Si el usuario cierra la ventana sin elegir, salimos del programa
                    return;
                }
                CamaraActiva = dialog.CamaraSeleccionada;
            }

            // 2. INICIALIZAR PYTHON
            string pathEntorno = @"C:\Ruta\A\Tu\ultravisor_env"; // PON TU RUTA
            try
            {
                PythonBridge.Initialize(pathEntorno);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error crítico arrancando IA:\n{ex.Message}", "Fallo", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // 3. ARRANCAR LA INTERFAZ PRINCIPAL
            // Podemos pasarle el nombre de la cámara al título de la ventana
            var mainForm = new MainForm();
            mainForm.Text = $"ULTRAVISOR - [{CamaraActiva}]";
            Application.Run(mainForm);
        }
    }
}