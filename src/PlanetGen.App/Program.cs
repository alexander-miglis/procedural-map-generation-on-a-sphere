namespace PlanetGen.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // Diagnostic: report which rendering backend this machine resolves to, then exit. Useful
        // for support questions and for checking GPU availability without opening the window.
        int probe = Array.IndexOf(args, "--probe-backend");
        if (probe >= 0)
        {
            // --probe-backend [reportFile] [surface] [shotFile.png] [width height [regions]]
            var rest = args.Skip(probe + 1).ToArray();
            bool surface = rest.Contains("surface", StringComparer.OrdinalIgnoreCase);
            var words = rest.Where(a => !int.TryParse(a, out _)
                                     && !a.Equals("surface", StringComparison.OrdinalIgnoreCase)).ToArray();
            string? file = words.FirstOrDefault(a => !a.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
            string? shot = words.FirstOrDefault(a => a.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
            var numbers = rest.Where(a => double.TryParse(a, System.Globalization.CultureInfo.InvariantCulture, out _))
                              .Select(a => double.Parse(a, System.Globalization.CultureInfo.InvariantCulture))
                              .ToArray();

            int w = numbers.Length > 0 ? (int)numbers[0] : 0;
            int h = numbers.Length > 1 ? (int)numbers[1] : 0;
            int regions = numbers.Length > 2 ? (int)numbers[2] : 25000;
            int scalePercent = numbers.Length > 3 ? (int)numbers[3] : 100;
            double[] camera = numbers.Skip(4).ToArray();

            string report = MainForm.ProbeBackend(w, h, regions, scalePercent, surface, shot, camera);
            if (file != null) File.WriteAllText(file, report);
            else MessageBox.Show(report, "PlanetGen rendering backend");
            return;
        }

        Application.Run(new MainForm());
    }
}
