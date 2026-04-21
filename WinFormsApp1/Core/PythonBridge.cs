using Python.Runtime;
using System;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.Text.Json;

namespace WinFormsApp1.Core
{
    public static class PythonBridge
    {
        private static bool _isInitialized = false;

        /// <summary>
        /// Inicializa el motor de Python.dll dentro del proceso de C#.
        /// </summary>
        /// <param name="venvPath">Ruta al entorno virtual de Python creado en el Paso 3</param>
        public static void Initialize(string venvPath)
        {
            if (_isInitialized) return;

            try
            {
                // 1. Localizar la DLL de Python (Ajustar según tu versión, ej: python311.dll)
                string pythonDll = Path.Combine(venvPath, "Scripts", "python311.dll");

                // Si no está en Scripts, buscamos en el path global (esto depende de cómo instalaste Python)
                if (!File.Exists(pythonDll))
                {
                    // Fallback a una ruta global común (ajusta si tienes Python 3.10, 3.11 o 3.12)
                    pythonDll = @"C:\Users\Usuario\AppData\Local\Programs\Python\Python39\python39.dll";
                }

                if (!File.Exists(pythonDll))
                    throw new FileNotFoundException($"No se encontró python.dll en: {pythonDll}");

                Runtime.PythonDLL = pythonDll;

                // 2. Configurar el Path para que Python encuentre las librerías del entorno virtual (site-packages)
                string sitePackages = Path.Combine(venvPath, "Lib", "site-packages");
                Environment.SetEnvironmentVariable("PYTHONPATH", sitePackages, EnvironmentVariableTarget.Process);

                // 3. Arrancar el motor
                PythonEngine.Initialize();
                PythonEngine.BeginAllowThreads(); // Vital para no bloquear la UI de Windows Forms

                _isInitialized = true;
            }
            catch (Exception ex)
            {
                throw new Exception($"Fallo crítico al inicializar el puente con Python:\n{ex.Message}");
            }
        }

        /// <summary>
        /// Apaga el motor de Python de forma segura al cerrar el programa.
        /// </summary>
        /// <summary>
        /// Apaga el motor de Python de forma segura al cerrar el programa.
        /// </summary>
        /// 
        // Asegúrate de tener estos using arriba:
        // using System.Diagnostics;
        // using System.Drawing.Imaging;
        // using System.Text.Json;
        // using System.IO;

        public static async Task<List<Point[]>> SegmentarConIA(Bitmap imagen, int sensibilidad, int separacion, int erosion, int suavizado, string filtroEspacial, Rectangle? boundingBoxGuia = null)
        {
            using var ms = new MemoryStream();
            imagen.Save(ms, ImageFormat.Png);
            string base64Image = Convert.ToBase64String(ms.ToArray());

            object bbox = null;
            if (boundingBoxGuia.HasValue)
            {
                // Le damos un pequeño margen de 30 píxeles por si el siguiente aguacate es un poco más grande
                var b = boundingBoxGuia.Value;
                bbox = new { x = b.X, y = b.Y, w = b.Width, h = b.Height };
            }

            var payload = new { image = base64Image, sens = sensibilidad, sep = separacion, ero = erosion, sua = suavizado, fEsp = filtroEspacial, box = bbox };
            string jsonInput = JsonSerializer.Serialize(payload);

            // Buscamos la ruta exacta del script donde sea que se esté ejecutando el programa
            string scriptPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core", "segmentation.py");

            var psi = new ProcessStartInfo
            {
                FileName = @"C:\Users\Usuario\Desktop\EL SEGMENTATOR\ULTRAVISOR\ultravisor_env\Scripts\python.exe", // Ruta completa a tu python.exe
                Arguments = $"\"{scriptPath}\"",
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);

            // Atrapamos la escritura en un try-catch para evitar el error de "canalización cerrada"
            try
            {
                await process.StandardInput.WriteLineAsync(jsonInput);
                process.StandardInput.Close();
            }
            catch (Exception)
            {
                // Si falla aquí, significa que Python murió instantáneamente. 
                // No hacemos nada para dejar que el código de abajo lea el error real.
            }

            string jsonOutput = await process.StandardOutput.ReadToEndAsync();
            string errors = await process.StandardError.ReadToEndAsync();
            process.WaitForExit();

            // Si Python arrojó algún error, lo mostramos claro y cristalino
            if (!string.IsNullOrEmpty(errors))
            {
                throw new Exception("PYTHON DICE:\n" + errors);
            }

            var poligonos = JsonSerializer.Deserialize<List<Point[]>>(jsonOutput);
            return poligonos ?? new List<Point[]>();
        }
        public static void Shutdown()
        {
            if (!_isInitialized) return;

            try
            {
                PythonEngine.Shutdown();
            }
            catch (PlatformNotSupportedException)
            {
                // .NET 10 ha eliminado BinaryFormatter, que pythonnet usa al cerrarse.
                // Lo ignoramos porque el proceso del programa ya está muriendo de todos modos.
            }
            catch (Exception)
            {
                // Ignoramos cualquier otro berrinche de Python al apagarse.
            }
            finally
            {
                _isInitialized = false;
            }
        }

        /// <summary>
        /// Método de prueba para confirmar que C# y Python están hablando correctamente.
        /// </summary>
        public static string TestConnection()
        {
            if (!_isInitialized) return "Python no está inicializado.";

            // Usamos GIL (Global Interpreter Lock) para ejecutar código Python de forma segura
            using (Py.GIL())
            {
                // Importamos sys y numpy directamente desde C#
                dynamic sys = Py.Import("sys");
                dynamic np = Py.Import("numpy");

                string version = sys.version;
                string npVersion = np.__version__;

                return $"¡Conexión Exitosa!\nPython Versión: {version}\nNumpy Versión: {npVersion}";
            }
        }
    }
}