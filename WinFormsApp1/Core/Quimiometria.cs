using System;
using System.Linq;

namespace WinFormsApp1.Core
{
    public static class Quimiometria
    {
        public static double[] AplicarFiltro(double[] espectroCrudo, string nombreFiltro)
        {
            if (espectroCrudo == null || espectroCrudo.Length == 0) return espectroCrudo;

            if (nombreFiltro.Contains("SNV")) return AplicarSNV(espectroCrudo);
            if (nombreFiltro.Contains("Min-Max")) return AplicarMinMax(espectroCrudo);
            if (nombreFiltro.Contains("Savitzky-Golay")) return SavitzkyGolay(espectroCrudo, false);
            if (nombreFiltro.Contains("1ª Derivada")) return SavitzkyGolay(espectroCrudo, true);

            return espectroCrudo; // Devuelve Raw si no hay filtro
        }

        private static double[] AplicarSNV(double[] espectro)
        {
            double mean = espectro.Average();
            // Desviación Estándar de la Población (Sigma)
            double variance = espectro.Average(v => Math.Pow(v - mean, 2));
            double std = Math.Sqrt(variance);

            if (std == 0) return espectro;
            return espectro.Select(v => (v - mean) / std).ToArray();
        }

        private static double[] AplicarMinMax(double[] espectro)
        {
            double min = espectro.Min();
            double max = espectro.Max();
            if (max == min) return espectro;

            return espectro.Select(v => (v - min) / (max - min)).ToArray();
        }

        private static double[] SavitzkyGolay(double[] espectro, bool derivada)
        {
            int n = espectro.Length;
            double[] res = new double[n];
            if (n < 5) return espectro;

            for (int i = 0; i < n; i++)
            {
                if (i < 2 || i >= n - 2) { res[i] = espectro[i]; continue; }

                if (!derivada)
                    res[i] = (-3 * espectro[i - 2] + 12 * espectro[i - 1] + 17 * espectro[i] + 12 * espectro[i + 1] - 3 * espectro[i + 2]) / 35.0;
                else
                    res[i] = (-2 * espectro[i - 2] - 1 * espectro[i - 1] + 1 * espectro[i + 1] + 2 * espectro[i + 2]) / 10.0;
            }
            return res;
        }
    }
}